\ What a connection has to remember. The words of the other files use the one in TLS, which those for programs set first.

\ One direction: its secret, and what follows from that
structure
  digest-size bytes: traffic-secret
  32 bytes: traffic-key
  12 bytes: traffic-nonce
  4 bytes: traffic-sealed                \ 0 as long as nothing is encrypted
  cell: traffic-count                    \ how many records there were with this key
end-structure traffic-size

16384 constant most-text                 \ in one record, which the standard decides
5 constant header-size
most-text header-size + 256 + constant record-room
131072 constant message-room             \ for a message of the handshake. Only certificates are long

16384 constant most-certificate

0 enum: tls-hello tls-extensions tls-certificate tls-proof tls-finish tls-open    \ what the server has to send next

structure
  cell: tls-connection                   \ of TCP
  cell: tls-step
  cell: tls-ended
  cell: tls-arrived                      \ what has come and was not looked at yet
  cell: tls-arrived-length
  cell: tls-record-length                \ how much of the record is there
  cell: tls-messages-length
  32 bytes: tls-own-secret               \ for X25519
  32 bytes: tls-session                  \ a number that the server has to repeat
  digest-size bytes: tls-main-secret
  256 bytes: tls-name                    \ of the server, after its length in one byte
  most-certificate bytes: tls-certificate-text    \ that of the server
  cell: tls-certificate-length
  hash-size bytes: tls-hash              \ of all messages of the handshake
  traffic-size bytes: tls-reading
  traffic-size bytes: tls-writing
  record-room bytes: tls-record
  record-room bytes: tls-out
  message-room bytes: tls-messages
end-structure tls-size

0 value tls
tls-size 4095 + 4096 / constant tls-pages

: wrong-message ( flag -- ) abort" the server sent an encrypted message that makes no sense" ;
