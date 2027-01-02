\ The messages until both sides have the same keys, and the few that can come later

digest-size buffer: expected-code
digest-size 4 + buffer: finish-message
create change-text 1 c,

: check-finish ( -- ) \ before this message is added to the hash
  tls tls-reading expected-code finish-code
  digest-size take expected-code digest-size same-bytes?
  0= abort" the first messages of the connection were changed on the way"
  at-end? 0= wrong-message ;

: make-finish ( -- ) \ when the hash has all messages of the server
  tls tls-writing new-keys
  finish-message put-at  message-finish put-c  0 put-c  digest-size put-w
  tls tls-writing put-place finish-code ;

\ Devices on the way that only know TLS 1.2 expect the first record, which is not encrypted.
: send-finish ( -- )
  0 tls tls-writing traffic-sealed l!  change-text 1 type-change send-record  1 tls tls-writing traffic-sealed l!
  finish-message digest-size 4 + type-handshake send-record
  start-sending ;

\ New keys for reading, and also for sending if the server wants that
5 buffer: renew-message
: renew ( -- )
  take-c  dup 1 > at-end? 0= or wrong-message
  tls tls-reading renew-keys
  if
    renew-message put-at  message-renew put-c  0 put-c  1 put-w  0 put-c
    renew-message 5 type-handshake send-record
    tls tls-writing renew-keys
  then ;

\ The keys for reading change after these, so they have to be the last message in their record.
: last-message? ( type -- flag ) dup message-answer =  over message-finish = or  swap message-renew = or ;

: read-message { message length type -- } \ LENGTH includes the four bytes of the header
  message 4 + length 4 - read-part
  tls tls-step @ case
    tls-hello of
      type message-answer <> wrong-message  read-answer
      message length tls tls-hash add-to-hash  handshake-secrets  tls-extensions endof
    tls-extensions of
      type message-extensions <> wrong-message
      message length tls tls-hash add-to-hash  tls-certificate endof
    tls-certificate of
      type message-request = abort" the server wants to know who is asking, which is not possible here"
      type message-certificate <> wrong-message
      message length tls tls-hash add-to-hash  tls-proof endof
    tls-proof of
      type message-proof <> wrong-message
      message length tls tls-hash add-to-hash  tls-finish endof
    tls-finish of
      type message-finish <> wrong-message  check-finish
      message length tls tls-hash add-to-hash  make-finish  text-secrets  send-finish  tls-open endof
    tls-open of
      type message-renew = if renew else type message-ticket <> wrong-message then  tls-open endof
    true wrong-message
  endcase
  tls tls-step ! ;

\ Several messages can be in one record, and a message in several records.
: add-messages { text length -- }
  length 0= wrong-message
  tls tls-messages-length @ length + message-room > abort" the server sent a message that is too long"
  text tls tls-messages tls tls-messages-length @ + length move  length tls tls-messages-length +! ;

: read-messages { | length type -- }
  begin
    tls tls-messages-length @ 4 < if exit then
    tls tls-messages net-l@ $ffffff and 4 + to length
    length message-room > abort" the server sent a message that is too long"
    tls tls-messages-length @ length < if exit then
    tls tls-messages c@ to type
    type last-message?  tls tls-messages-length @ length <> and wrong-message
    tls tls-messages length type read-message
    length negate tls tls-messages-length +!
    tls tls-messages length + tls tls-messages tls tls-messages-length @ move
  again ;

\ An alert is the last message before the end. Number 0 is the usual end, and all others are errors.
: read-alert { text length -- }
  length 2 <> wrong-message
  text 1+ c@ case
    0 of true tls tls-ended ! endof
    40 of true no-common endof
    70 of true abort" the server does not have TLS 1.3" endof
    112 of true abort" the server does not know this name" endof
    true abort" the server has refused the encrypted connection"
  endcase ;
