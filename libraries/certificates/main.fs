\ Certificates (X.509, RFC 5280): a text that says whose key this is, with the signature of somebody who has checked that.
\
\   certificate-size buffer: c
\   address length c read-certificate      -- flag, which is false if this is no certificate that can be understood
\   c issuer signed-by?                    -- whether the key in the certificate ISSUER has made the signature of C
\
\ Whether a certificate is for a certain web site, and whether its issuer can be trusted, is not decided here yet.

default-words binary-words crypto-words internals
part certificate-words

include libraries/certificates/der.fs
include libraries/certificates/reading.fs
include libraries/certificates/signatures.fs
