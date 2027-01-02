\ The words for programs

: start-tls { name length connection | memory -- tls }
  length 1 256 within 0= abort" that is not the name of a server"
  tls-pages pages dup 0= abort" there is not enough memory" to memory
  memory to tls  tls tls-size erase  connection tls tls-connection !  tls tls-hash start-hash
  name length tls tls-name place-text
  name length ['] send-hello catch ?dup if memory tls-pages free-pages throw then
  memory ;

\ The text of the last record, until the next one. Its length is 0 after other records.
0 value new-text  0 value new-length

: one-record ( -- flag ) \ false if none has come completely
  0 to new-length
  next-record 0= if false exit then { text length type }
  tls tls-messages-length @ 0<>  type type-handshake <> and wrong-message
  type case
    type-handshake of text length add-messages read-messages endof
    type-alert of text length read-alert endof
    type-text of
      tls tls-step @ tls-open <> wrong-message  text to new-text  length to new-length endof
    true wrong-message
  endcase true ;

: tls-ready? ( tls -- flag )
  to tls
  begin tls tls-step @ tls-open <> while
    tls tls-ended @ abort" the server has ended the connection too early"
    one-record 0= if false exit then
  repeat true ;

: send-tls ( text length tls -- )
  to tls  tls tls-step @ tls-open <> abort" the encrypted connection is not ready" { text length | part -- }
  begin length 0> while
    length most-text min to part
    text part type-text send-record
    text part + to text  length part - to length
  repeat ;

\ With 0 ms, this does not wait.
: receive-tls ( ms tls -- text length true | false )
  to tls  uptime + { end -- }
  begin
    tls tls-ended @ if tls 0 true exit then
    one-record if
      new-length if new-text new-length true exit then
    else
      uptime end < 0= if false exit then  1 ms
    then
  again ;

create end-text 1 c, 0 c,                \ a warning with the number 0, which means that nothing else follows
: say-end ( -- ) tls tls-step @ tls-open = if end-text 2 type-alert send-record then ;
: close-tls { old | connection -- }
  old to tls  old tls-connection @ to connection
  ['] say-end catch drop
  old tls-size erase  old tls-pages free-pages  0 to tls
  connection close-tcp ;

export start-tls tls-ready? send-tls receive-tls close-tls
