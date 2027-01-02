#!/usr/bin/env python3
"""Creates the signatures and certificates in tests/certificates, which the OS has to accept or refuse.

They are in the repository, so this is only needed after a change to this script. It uses the library cryptography, which
contains OpenSSL, so the OS is compared with another program. Every run makes new keys.

signatures.bin has records with a byte each for the kind of key, the hash and whether the signature is right, and then the key,
the text and the signature, each after its length in two bytes. Numbers have their lowest byte first.
"""
import hashlib
import random
import struct
from datetime import datetime
from pathlib import Path

from cryptography import x509
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec, padding, rsa
from cryptography.hazmat.primitives.asymmetric.utils import decode_dss_signature
from cryptography.x509.oid import ExtendedKeyUsageOID, NameOID

FOLDER = Path(__file__).resolve().parent.parent / "tests/certificates"
HASHES = [hashes.SHA256(), hashes.SHA384(), hashes.SHA512()]
RSA, PSS, P256, P384 = range(4)
CURVES = {P256: (ec.SECP256R1(), 32, 0xffffffff00000000ffffffffffffffffbce6faada7179e84f3b9cac2fc632551),
          P384: (ec.SECP384R1(), 48, 0xffffffffffffffffffffffffffffffffffffffffffffffffc7634d81f4372ddf581a0db248b0a77aecec196accc52973)}
chance = random.Random(3)


def part(data):
    return struct.pack("<H", len(data)) + data


def public_bytes(key):
    """RSA: the length of the modulus and both numbers. ECDSA: the point."""
    if isinstance(key, rsa.RSAPublicKey):
        numbers = key.public_numbers()
        modulus = numbers.n.to_bytes((key.key_size + 7) // 8, "big")
        return part(modulus) + numbers.e.to_bytes((numbers.e.bit_length() + 7) // 8, "big")
    return key.public_bytes(serialization.Encoding.X962, serialization.PublicFormat.UncompressedPoint)


def signatures():
    records = []

    def add(kind, hash_number, right, key, text, signature):
        records.append(bytes([kind, hash_number, right]) + part(key) + part(text) + part(signature))

    def changed(data):
        at = chance.randrange(len(data))
        return data[:at] + bytes([data[at] ^ 1 << chance.randrange(8)]) + data[at + 1:]

    # The sizes include some that are not a multiple of 64 or 8 bits.
    for bits, exponent in (2048, 65537), (2048, 3), (2049, 65537), (2055, 65537), (3072, 65537), (4096, 65537):
        secret = rsa.generate_private_key(exponent, bits)
        key = public_bytes(secret.public_key())
        for number, kind in enumerate(HASHES):
            text = chance.randbytes(chance.randrange(400))
            old = secret.sign(text, padding.PKCS1v15(), kind)
            new = secret.sign(text, padding.PSS(padding.MGF1(kind), kind.digest_size), kind)
            other = secret.sign(text, padding.PSS(padding.MGF1(kind), 20), kind)         # not as many random bytes as the hash has
            for form, signature in (RSA, old), (PSS, new):
                add(form, number, 1, key, text, signature)
                add(form, number, 0, key, text, changed(signature))
                add(form, number, 0, key, text + b".", signature)
                add(form, (number + 1) % 3, 0, key, text, signature)
                add(form, number, 0, changed(key[:-3]) + key[-3:], text, signature)
                add(form, number, 0, key, text, signature[1:])
            add(PSS, number, 0, key, text, other)
            add(RSA, number, 0, key, text, new)
            add(PSS, number, 0, key, text, old)
        top = int.from_bytes(key[2:-3] if exponent > 3 else key[2:-1], "big")
        size = (bits + 7) // 8
        for number in 0, 1, top - 1, top:
            add(RSA, 0, 0, key, b"abc", number.to_bytes(size, "big"))
            add(PSS, 0, 0, key, b"abc", number.to_bytes(size, "big"))
    short = rsa.generate_private_key(65537, 1024)
    add(RSA, 0, 0, public_bytes(short.public_key()), b"abc", short.sign(b"abc", padding.PKCS1v15(), HASHES[0]))

    for kind, (curve, size, order) in CURVES.items():
        for turn in range(12):
            # Small secrets, and the one that makes the key the opposite of the base point, lead to special cases.
            secret = ec.derive_private_key([1, 2, order - 1][turn], curve) if turn < 3 else ec.generate_private_key(curve)
            key = public_bytes(secret.public_key())
            number = turn % 3
            text = chance.randbytes(turn * 20)
            r, s = decode_dss_signature(secret.sign(text, ec.ECDSA(HASHES[number])))
            pair = lambda r, s: r.to_bytes(size, "big") + s.to_bytes(size, "big")
            add(kind, number, 1, key, text, pair(r, s))
            add(kind, number, 1, key, text, pair(r, order - s))
            add(kind, number, 0, key, text, changed(pair(r, s)))
            add(kind, number, 0, key, text + b".", pair(r, s))
            add(kind, number, 0, changed(key), text, pair(r, s))
            add(kind, (number + 1) % 3, 0, key, text, pair(r, s))
            for wrong in (0, s), (r, 0), (order, s), (r, order), (0, 0), (r, s + order if s + order < 1 << 8 * size else 0), (1, 1):
                add(kind, number, 0, key, text, pair(*wrong))
            add(kind, number, 0, b"\0" * len(key), text, pair(r, s))
            add(kind, number, 0, b"\4" + b"\0" * (len(key) - 1), text, pair(r, s))
    return struct.pack("<H", len(records)) + b"".join(records)


def name(text):
    return x509.Name([x509.NameAttribute(NameOID.ORGANIZATION_NAME, "uefi-os tests"), x509.NameAttribute(NameOID.COMMON_NAME, text)])


def certificate(subject, key, issuer, issuer_key, kind=HASHES[0], start=datetime(2026, 1, 1), end=datetime(2049, 12, 31, 23, 59, 59), extensions=()):
    builder = (x509.CertificateBuilder().subject_name(name(subject)).issuer_name(name(issuer)).public_key(key.public_key())
               .serial_number(chance.getrandbits(150)).not_valid_before(start).not_valid_after(end))
    for extension, critical in extensions:
        builder = builder.add_extension(extension, critical)
    return builder.sign(issuer_key, kind)


def usage(**wanted):
    names = ("digital_signature", "content_commitment", "key_encipherment", "data_encipherment", "key_agreement", "key_cert_sign",
             "crl_sign", "encipher_only", "decipher_only")
    return x509.KeyUsage(**{n: wanted.get(n, False) for n in names})


def certificates():
    """Pairs of a certificate and the position of its issuer, which comes before it"""
    authority = lambda below=None: (x509.BasicConstraints(True, below), True)
    signer, server = (usage(key_cert_sign=True, crl_sign=True), True), (usage(digital_signature=True), True)
    names = lambda *texts: (x509.SubjectAlternativeName([x509.DNSName(t) for t in texts]), False)
    purposes = lambda *kinds: (x509.ExtendedKeyUsage(kinds), False)
    rsa4096, rsa2048, rsa3072 = (rsa.generate_private_key(65537, n) for n in (4096, 2048, 3072))
    p256, p384, other = (ec.generate_private_key(c) for c in (ec.SECP256R1(), ec.SECP384R1(), ec.SECP521R1()))
    result = []

    def add(issuer, *arguments, **more):
        result.append((certificate(*arguments, **more), issuer))

    add(0, "Root with RSA", rsa4096, "Root with RSA", rsa4096, HASHES[2], extensions=[authority(), signer])
    add(1, "Root with P-384", p384, "Root with P-384", p384, HASHES[1], end=datetime(2070, 2, 28, 1, 2, 3), extensions=[signer, authority(1)])
    add(0, "Between", p256, "Root with RSA", rsa4096, HASHES[1], extensions=[authority(0), signer, purposes(ExtendedKeyUsageOID.SERVER_AUTH)])
    add(1, "Between", rsa3072, "Root with P-384", p384, HASHES[0], start=datetime(1999, 12, 31), extensions=[authority(0), signer])
    add(2, "gate.test", rsa2048, "Between", p256, HASHES[0], extensions=[names("gate.test", "*.gate.test"), server, purposes(ExtendedKeyUsageOID.SERVER_AUTH)])
    add(3, "gate.test", p256, "Between", rsa3072, HASHES[2], extensions=[names("gate.test"), (x509.BasicConstraints(False, None), True)])
    add(2, "mail", p384, "Between", p256, HASHES[2], extensions=[purposes(ExtendedKeyUsageOID.EMAIL_PROTECTION), (usage(key_agreement=True), False)])
    add(2, "anything", p384, "Between", p256, HASHES[1], extensions=[purposes(ExtendedKeyUsageOID.ANY_EXTENDED_KEY_USAGE)])
    add(2, "no authority", p384, "Between", p256, extensions=[authority(), (usage(digital_signature=True), True)])
    add(0, "strange", p384, "Root with RSA", rsa4096, extensions=[(x509.NameConstraints([x509.DNSName("test")], None), True)])
    add(0, "not important", p384, "Root with RSA", rsa4096, extensions=[(x509.NameConstraints([x509.DNSName("test")], None), False)])
    add(0, "another curve", other, "Root with RSA", rsa4096)
    add(11, "signed with another curve", p256, "another curve", other)
    return result


def summary(c):
    """A hash of everything that the OS reads from a certificate, in the order of tests/certificates.fs"""
    def extension(kind, get, otherwise):
        try:
            return get(c.extensions.get_extension_for_class(kind).value)
        except x509.ExtensionNotFound:
            return otherwise
    number = lambda n: struct.pack("<q", int(n))
    key = c.public_key()
    curve = getattr(getattr(key, "curve", None), "name", "")
    kind = 1 if isinstance(key, rsa.RSAPublicKey) else {"secp256r1": 2, "secp384r1": 3}.get(curve, 0)
    signs = extension(x509.KeyUsage, lambda u: u.key_cert_sign, True)
    known = (x509.KeyUsage, x509.BasicConstraints, x509.ExtendedKeyUsage, x509.SubjectAlternativeName, x509.CertificatePolicies)
    below = extension(x509.BasicConstraints, lambda b: b.path_length, None)
    parts = [c.tbs_certificate_bytes, c.issuer.public_bytes(), c.subject.public_bytes(), c.signature,
             number(c.not_valid_before_utc.strftime("%Y%m%d%H%M%S")), number(c.not_valid_after_utc.strftime("%Y%m%d%H%M%S")), number(kind),
             number(extension(x509.BasicConstraints, lambda b: b.ca, False) and signs), number(-1 if below is None else below),
             number(extension(x509.KeyUsage, lambda u: u.digital_signature, True)),
             number(extension(x509.ExtendedKeyUsage, lambda p: bool({ExtendedKeyUsageOID.SERVER_AUTH, ExtendedKeyUsageOID.ANY_EXTENDED_KEY_USAGE} & set(p)), True)),
             number(any(e.critical and not isinstance(e.value, known) for e in c.extensions))]
    if kind == 1:
        parts.append(key.public_numbers().n.to_bytes(key.key_size // 8, "big"))
    return hashlib.sha256(b"".join(parts)).digest()


def bundle(pairs):
    """The number of certificates, and for each one that of its issuer, its summary, its length and the certificate itself"""
    return struct.pack("<H", len(pairs)) + b"".join(
        struct.pack("<H", issuer) + summary(c) + part(c.public_bytes(serialization.Encoding.DER)) for c, issuer in pairs)


def main():
    FOLDER.mkdir(exist_ok=True)
    (FOLDER / "certificates.bin").write_bytes(bundle(certificates()))
    (FOLDER / "signatures.bin").write_bytes(signatures())


if __name__ == "__main__":
    main()
