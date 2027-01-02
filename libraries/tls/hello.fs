\ The first message, with everything that this side can do

\ Parts whose length comes before them are written first, and the length then goes to the place that was left for it.
: begin-part ( -- place ) put-place  0 put-w ;
: end-part ( place -- ) put-place over - 2 - swap net-w! ;
: begin-message ( type -- place ) put-c 0 put-c begin-part ;      \ A length here has three bytes, but these messages are short.

1 constant message-hello                 2 constant message-answer
4 constant message-ticket                8 constant message-extensions
11 constant message-certificate          13 constant message-request
15 constant message-proof                20 constant message-finish
24 constant message-renew

0 constant about-name                    10 constant about-groups
13 constant about-signatures             43 constant about-versions
51 constant about-keys

$1303 constant chacha20-sha256           \ the only method, as all servers with TLS 1.3 should know it
29 constant group-x25519

\ The names of servers are sent without encryption. An address in numbers is no name.
: put-name { name length | part list -- }
  name length text>address if drop exit then
  about-name put-w begin-part to part  begin-part to list
  0 put-c  length put-w  name length put-bytes  list end-part part end-part ;

\ Signatures that can be checked here: ECDSA, and RSA in its newer form. The older one is only for the certificates.
: put-methods ( -- ) $0403 put-w $0503 put-w  $0804 put-w $0805 put-w $0806 put-w  $0401 put-w $0501 put-w $0601 put-w ;

: put-hello { name length | message extensions part list -- }
  tls tls-messages put-at
  message-hello begin-message to message
  $0303 put-w  put-place 32 random-bytes  32 +to put-place
  32 put-c  tls tls-session 32 put-bytes
  2 put-w  chacha20-sha256 put-w  1 put-c 0 put-c
  begin-part to extensions
  name length put-name
  about-versions put-w  3 put-w  2 put-c $0304 put-w
  about-groups put-w  begin-part to part  2 put-w  group-x25519 put-w  part end-part
  about-signatures put-w  begin-part to part  begin-part to list
  put-methods  list end-part part end-part
  about-keys put-w  begin-part to part  begin-part to list
  group-x25519 put-w  32 put-w
  tls tls-own-secret put-place public-key  32 +to put-place
  list end-part part end-part
  extensions end-part  message end-part ;

: send-hello ( name length -- )
  tls tls-own-secret 32 random-bytes  tls tls-session 32 random-bytes
  put-hello
  tls tls-messages dup put-length  2dup tls tls-hash add-to-hash  type-handshake send-record ;

\ ---- Reading messages. Every length in them could be wrong.

0 value part-at  0 value part-end
: take ( n -- address ) \ the next N bytes
  dup part-end part-at - u> wrong-message  part-at swap +to part-at ;
: take-c ( -- n ) 1 take c@ ;
: take-w ( -- n ) 2 take net-w@ ;
: read-part ( address length -- ) over + to part-end to part-at ;
: at-end? ( -- flag ) part-at part-end = ;

\ Servers that want another group say so with an answer that has these bytes in place of the random ones.
create other-group-mark
$cf c, $21 c, $ad c, $74 c, $e5 c, $9a c, $61 c, $11 c, $be c, $1d c, $8c c, $02 c, $1e c, $65 c, $b8 c, $91 c,
$c2 c, $a2 c, $11 c, $16 c, $7a c, $bb c, $8c c, $5e c, $07 c, $9e c, $09 c, $e2 c, $c8 c, $a8 c, $33 c, $9c c,

: no-common ( flag -- ) abort" the server has no encryption method that is known here" ;

: read-keys ( -- ) \ the public key of the server
  take-w group-x25519 <> no-common  take-w 32 <> wrong-message
  tls tls-own-secret 32 take shared shared-secret 0= wrong-message
  tls tls-own-secret 32 erase ;

: read-answer { | version keys next end -- }
  2 take drop
  32 take other-group-mark 32 same-bytes? no-common
  take-c 32 <> wrong-message  32 take tls tls-session 32 same-bytes? 0= wrong-message
  take-w chacha20-sha256 <> wrong-message  take-c wrong-message
  take-w part-end part-at - <> wrong-message
  part-end to end
  begin at-end? 0= while
    take-w take-w dup take swap read-part  part-end to next
    case
      about-versions of take-w to version  at-end? 0= wrong-message endof
      about-keys of keys wrong-message  read-keys  at-end? 0= wrong-message  true to keys endof
      true wrong-message
    endcase
    next to part-at  end to part-end
  repeat
  version $0304 <> keys 0= or no-common ;
