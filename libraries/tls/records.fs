\ Records: TLS sends everything in pieces with a header of five bytes, which are the type, a version and the length. After the first
\ messages, each one is sealed. Its real type is then the last byte of the text, and zeros may follow.

20 constant type-change                  \ has no meaning any more, but is still sent, so that TLS 1.3 looks like 1.2
21 constant type-alert
22 constant type-handshake
23 constant type-text

\ Each record needs another nonce: that of the direction, with the number of the record combined with its end.
12 buffer: nonce
: mix-byte ( byte address -- ) dup c@ rot 255 and xor swap c! ;
: make-nonce { traffic -- }
  traffic traffic-nonce nonce 12 move
  8 0 do traffic traffic-count @ i 8 * rshift  nonce 11 + i - mix-byte loop
  1 traffic traffic-count +! ;

: sealed? ( traffic -- flag ) traffic-sealed l@ 0<> ;

: put-header ( length type -- ) tls tls-out put-at  put-c $0303 put-w put-w ;

\ The text is copied, so it may be anywhere else. It has at most MOST-TEXT bytes.
: send-record { text length type -- }
  tls tls-writing sealed? if
    length 1+ tag-size + type-text put-header  text length put-bytes  type put-c
    tls tls-writing make-nonce
    tls tls-writing traffic-key nonce  tls tls-out header-size  tls tls-out header-size +  length 1+  seal
    length 1+ tag-size + to length
  else length type put-header  text length put-bytes then
  tls tls-out length header-size + tls tls-connection @ send-tcp ;

\ ---- Receiving. What TCP has received is copied until a record is complete.

: need-arrived ( -- flag ) \ whether something is there
  tls tls-arrived-length @ if true exit then
  0 tls tls-connection @ receive-tcp 0= if false exit then
  dup 0= abort" the server has ended the connection too early"
  tls tls-arrived-length !  tls tls-arrived !  true ;

: fill-record { wanted | part -- flag } \ whether the record has so many bytes now
  begin tls tls-record-length @ wanted < while
    need-arrived 0= if false exit then
    wanted tls tls-record-length @ - tls tls-arrived-length @ min to part
    tls tls-arrived @  tls tls-record tls tls-record-length @ +  part move
    part tls tls-record-length +!  part tls tls-arrived +!  part negate tls tls-arrived-length +!
  repeat true ;

: record-body ( -- length ) tls tls-record 3 + net-w@ ;

\ Older versions of TLS, and other protocols, have other bytes here.
: check-header ( -- )
  tls tls-record c@ type-change type-text 1+ within 0=  tls tls-record 1+ c@ 3 <> or
  abort" the server does not answer with TLS"
  record-body most-text 256 + > wrong-message ;

: open-record { | length -- text length type }
  record-body tag-size - to length
  tls tls-record c@ type-text <>  length 1 < or wrong-message
  tls tls-reading make-nonce
  tls tls-reading traffic-key nonce  tls tls-record header-size  tls tls-record header-size +  length  unseal
  0= abort" the encrypted data were changed on the way"
  tls tls-record header-size +
  begin length 0= wrong-message  length 1- to length  dup length + c@ until
  length most-text > wrong-message
  length over length + c@ ;

\ The text is valid until the next record is received.
: next-record ( -- text length type true | false )
  begin
    header-size fill-record 0= if false exit then  check-header
    record-body header-size + fill-record 0= if false exit then
    0 tls tls-record-length !
  tls tls-record c@ type-change = while
    tls tls-step @ tls-open =  record-body 1 <> or  tls tls-record header-size + c@ 1 <> or wrong-message
  repeat
  tls tls-reading sealed? if open-record else tls tls-record header-size + record-body  tls tls-record c@ then
  true ;
