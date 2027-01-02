"""Encrypted connections for the test network: the server side of TLS, from Python's library ssl, which uses OpenSSL.

What a server does depends on its port, and which certificate it has on the name that the client sends. Both the certificates and the
secret keys in tests/data/certificates/servers are only for these tests. They come from tools/testing/make-test-certificates.py.
"""
import ssl
from pathlib import Path

from test_pages import answer

CERTIFICATES = Path(__file__).resolve().parents[2] / "tests/data/certificates/servers"
PORTS = {
    443: "is a web server",
    444: "only has TLS 1.2",
    445: "only agrees on secrets with P-384",
    446: "changes a byte of its first text",
    447: "ends the connection without saying so in TLS",
    448: "sends everything back",
    449: "wants a certificate from the other side",
    450: "knows nothing of TLS",
    451: "is a web server that ends without saying so in TLS",
}


def choose(connection, name, context):
    """A name that begins with a star is that of a certificate for several names."""
    for file in CERTIFICATES / f"{name}.pem", CERTIFICATES / f"star.{str(name).partition('.')[2]}.pem":
        if file.is_file():
            other = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
            other.load_cert_chain(file)
            connection.context = other
            return None
    return ssl.ALERT_DESCRIPTION_UNRECOGNIZED_NAME if name else None


class Secure:
    def __init__(self, port):
        self.port, self.asked = port, b""
        self.ready = self.ended = False
        context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        context.load_cert_chain(CERTIFICATES / "gate.test.pem")
        context.sni_callback = choose
        if port == 444:
            context.maximum_version = ssl.TLSVersion.TLSv1_2
        else:
            context.minimum_version = ssl.TLSVersion.TLSv1_3
        if port == 445:
            context.set_ecdh_curve("secp384r1")
        if port == 449:
            context.verify_mode = ssl.CERT_REQUIRED
            context.load_verify_locations(CERTIFICATES / "gate.test.pem")
        self.arrived, self.out = ssl.MemoryBIO(), ssl.MemoryBIO()
        self.tls = context.wrap_bio(self.arrived, self.out, server_side=True)

    def take(self, data):
        """Returns what the server sends because of this, and whether the connection ends."""
        if self.port == 450:
            return b"HTTP/1.0 400 Bad Request\r\n\r\n", True
        self.arrived.write(data)
        before = b""
        try:
            if not self.ready:
                self.tls.do_handshake()
                self.ready = True
                before = self.out.read()
                if self.port in (446, 447):
                    self.tls.write(b"hello")
                    self.ended = self.port == 447
            while text := self.tls.read(65536):
                self.text(text)
        except ssl.SSLWantReadError:
            pass
        except ssl.SSLError:
            self.ended = True
        sent = self.out.read()
        if self.port == 446 and self.ready and sent:
            sent = sent[:-1] + bytes([sent[-1] ^ 1])
        return before + sent, self.ended

    def text(self, text):
        if self.port == 448:
            self.tls.write(text)
        elif self.port in (443, 451):
            self.asked += text
            if b"\r\n\r\n" in self.asked and not self.ended:
                page, self.ended = answer(self.asked)
                self.tls.write(page)
                if self.ended and self.port == 443:
                    try:
                        self.tls.unwrap()
                    except ssl.SSLWantReadError:
                        pass
