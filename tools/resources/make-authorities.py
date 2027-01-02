#!/usr/bin/env python3
"""Makes the list of authorities whose certificates the OS trusts: resources/authorities/authorities.der.
Usage: make-authorities.py FILE, a text with certificates between BEGIN and END lines

The list is that of Mozilla. Linux has it in /etc/ssl/certs/ca-certificates.crt, and https://curl.se/docs/caextract.html offers it, too.
The result is in the repository, so "make" does not need this. It is simply one certificate after the other, in the format DER.
"""
import base64
import re
import sys
from pathlib import Path

RESULT = Path(__file__).resolve().parents[2] / "resources/authorities/authorities.der"


def main():
    text = Path(sys.argv[1]).read_text(encoding="utf-8", errors="replace")
    found = re.findall(r"-----BEGIN CERTIFICATE-----(.*?)-----END CERTIFICATE-----", text, re.S)
    if not found:
        sys.exit("make-authorities.py: there are no certificates in this file")
    certificates = sorted({base64.b64decode(c) for c in found})
    RESULT.write_bytes(b"".join(certificates))
    print(f"{RESULT.name}: {len(certificates)} certificates, {RESULT.stat().st_size} bytes")


if __name__ == "__main__":
    main()
