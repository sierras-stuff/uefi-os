\ Certificates (X.509, RFC 5280): a text that says whose key this is, with the signature of somebody who has checked that.
\
\   certificate-size buffer: c
\   address length c read-certificate      -- flag, which is false if this is no certificate that can be understood
\   c issuer signed-by?                    -- whether the key in the certificate ISSUER has made the signature of C
\
\ trust.fs decides whether a server is the one that it claims to be.

default-words file-words net-words binary-words crypto-words internals
part certificate-words

include libraries/certificates/der.fs
include libraries/certificates/reading.fs
include libraries/certificates/signatures.fs
include libraries/certificates/trust.fs
