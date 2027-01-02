"""Encrypted connections for the test network: the server side of TLS, from Python's library ssl, which uses OpenSSL.

What a server does depends on its port. The certificate in tests/certificates/ is only for these tests. It was made with
openssl req -x509 -newkey ec -pkeyopt ec_paramgen_curve:P-256 -sha256 -nodes -days 36500 -subj /CN=gate.test -addext subjectAltName=DNS:gate.test
"""
import ssl
from pathlib import Path

from test_pages import answer

CERTIFICATE = Path(__file__).resolve().parent.parent / "tests/certificates/gate.pem"
PORTS = {
    443: "is a web server",
    444: "only has TLS 1.2",
    445: "only agrees on secrets with P-384",
    446: "changes a byte of its first text",
    447: "ends the connection without saying so in TLS",
    448: "sends everything back",
    449: "wants a certificate from the other side",
    450: "knows nothing of TLS",
}


def only_gate(connection, name, context):
    return None if name == "gate.test" else ssl.ALERT_DESCRIPTION_UNRECOGNIZED_NAME


class Secure:
    def __init__(self, port):
        self.port, self.asked = port, b""
        self.ready = self.ended = False
        context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        context.load_cert_chain(CERTIFICATE)
        context.sni_callback = only_gate
        if port == 444:
            context.maximum_version = ssl.TLSVersion.TLSv1_2
        else:
            context.minimum_version = ssl.TLSVersion.TLSv1_3
        if port == 445:
            context.set_ecdh_curve("secp384r1")
        if port == 449:
            context.verify_mode = ssl.CERT_REQUIRED
            context.load_verify_locations(CERTIFICATE)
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
        elif self.port == 443:
            self.asked += text
            if b"\r\n\r\n" in self.asked and not self.ended:
                page, self.ended = answer(self.asked)
                self.tls.write(page)
                if self.ended:
                    try:
                        self.tls.unwrap()
                    except ssl.SSLWantReadError:
                        pass
