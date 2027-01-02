\ TLS 1.3 (RFC 8446): encrypted connections, as for web sites with https. This side is always the client.
\
\   name length connection start-tls       -- a new encrypted connection on one of TCP, or an error. NAME is that of the server
\   tls tls-ready?                         -- does not wait. True as soon as texts can be sent
\   text length tls send-tls
\   ms tls receive-tls                     -- text length true, or false if nothing has come. A length of 0 means the end
\   tls close-tls                          -- also after an error. Closes the connection of TCP, too
\
\ TLS-READY? causes an error if the server cannot prove that it is the one with this name (libraries/certificates/trust.fs).

default-words net-words internals crypto-words internals certificate-words
part tls-words

include libraries/tls/state.fs
include libraries/tls/records.fs
include libraries/tls/secrets.fs
include libraries/tls/hello.fs
include libraries/tls/handshake.fs
include libraries/tls/connections.fs
