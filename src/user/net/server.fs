\ The server for the network: deals with what arrives, and answers requests (common/net/requests.fs).

: handle-frame { frame length -- }
  length frame-header < if exit then
  frame frame-from to from-mac
  frame length frame-header /string      \ what is in it
  frame frame-kind net-w@ case
    kind-arp of handle-arp endof
    kind-ip of open-packet case
      protocol-icmp of handle-icmp endof
      protocol-udp of handle-udp endof
      protocol-tcp of handle-tcp endof
    endcase endof
    nip nip
  endcase ;
: handle-frames ( -- ) begin frame-here? while next-frame handle-frame frame-done repeat ;

\ ---- Requests. Each word returns a text and a number.

: done ( -- text length n ) 0 no-text ;

: for-need ( -- text length n ) need-address done ;
6 cells buffer: status
: for-status ( -- text length n )
  need-address
  our-address status !  our-mask status 8 + !  gateway status 16 + !  name-server status 24 + !
  our-mac status 32 + move-mac  status 6 cells 0 ;
: for-place ( -- text length n )
  need-card  end-dhcp
  0 number to our-address  1 number to our-mask  2 number to gateway  3 number to name-server
  0 to renew-at  0 to lease-end  done ;
: for-look-up ( -- text length n ) need-address  0 data-after look-up no-text ;
1232 constant query-room                 \ for the answer. More could be split on its way.
: for-query ( -- text length ms ) \ the answer as it came, for DIG
  need-address  0 number to dns-server  check-name-server
  2 data-after 1 number query-room make-question  ask-name-server { ms }
  dns-start dns-end over - mail-size min  ms ;
: for-echo ( -- text length n ) need-address  0 number dup mac-for swap send-echo no-text ;
: for-echoed ( -- text length ms ) 0 number echo-time no-text ;

: for-open-udp ( -- text length handle )
  0 number asker open-socket socket-place handle-entry @ no-text ;
: for-close-udp ( -- text length n ) 0 number checked-socket close-socket done ;
: check-message ( length -- ) max-message > abort" that is too long for one message" ;
: for-send-udp ( -- text length n ) \ numbers: address, port, socket
  3 data-after nip check-message  2 number checked-socket { from }
  need-address
  3 data-after 0 number 1 number from  0 number mac-for  send-message done ;
2 cells max-message + buffer: letter
: for-receive-udp ( -- text length n ) \ address, port, and the message
  0 number checked-socket take 0= if later then
  { text length address port }
  address letter !  port letter 8 + !  text letter 16 + length move  letter length 16 + 0 ;

: for-open-tcp ( -- text length handle ) need-address  0 number 1 number open-connection no-text ;
: for-opened ( -- text length n ) 0 number check-answer done ;
: for-close-tcp ( -- text length n ) 0 number close-connection done ;
: for-send-tcp ( -- text length count ) 1 data-after 0 number put-text no-text ;
: for-receive-tcp ( -- text length n ) 1 number 0 number next-text 0 ;

create request-words                     \ in the order of requests.fs
' for-need , ' for-status , ' for-place , ' for-look-up , ' for-query , ' for-echo , ' for-echoed ,
' for-open-udp , ' for-close-udp , ' for-send-udp , ' for-receive-udp ,
' for-open-tcp , ' for-opened , ' for-close-tcp , ' for-send-tcp , ' for-receive-tcp ,
: do-request ( code -- text length n )
  dup 0 request-kinds within 0= abort" the network knows no such request"
  cells request-words + @ execute ;
: network-reply ( text length code -- text length n )
  -rot begin-request  message-sender to asker
  asker 0< if drop 0 no-text exit then   \ It has ended, for example with Ctrl-C, so nobody waits for this.
  ['] do-request catch
  dup later-error = if 2drop later-code no-text exit then  throw ;

\ ---- The loop

\ Closes what belongs to processes that have ended.
1000 constant owner-check-ms  0 value owners-checked
0 value others-own                       \ how many places belong to processes
: close-place ( place -- )
  2 /mod swap for-connection = if connection to tcp end-tcp else socket close-socket then ;
: check-owners ( -- )
  uptime owners-checked - owner-check-ms < if exit then  uptime to owners-checked
  0 to others-own
  ['] handle-entry room-of 0 do
    i handle-entry @ 0<>  i handle-owner @ dup 0= swap for-server = or 0= and if
      1 +to others-own
      i handle-owner @ sender-exists? 0= if i close-place  0 i handle-owner ! then
    then
  loop ;

\ When to go on, even if nothing comes: soon while a connection may have to send something again.
: busy-connection? ( -- flag )
  ['] connection room-of 0 do
    i connection to tcp  phase @ dup unused <> swap ended <> and if true unloop exit then
  loop false ;
: next-look ( -- time )
  busy-connection? if uptime 10 + exit then
  others-own if uptime owner-check-ms + exit then  whenever ;
\ What to wait for besides messages: a frame, or room for one if there is none
create awaited 2 16 * allot
: wait-network ( -- message? )
  our-board board-arrived awaited !  frames-read awaited 8 + !
  our-board board-gone awaited 16 + !  frames-written queue-length - awaited 24 + !
  awaited  room? if 16 else 32 then  next-look wait-changes ;
: network-loop { xt -- } \ with the word for requests
  random $fffff and to handle-count      \ so that handles from before a restart mean nothing
  begin
    our-board if
      wait-network  handle-frames
    else true then
    if xt serve-message  1 to others-own then              \ or more, which CHECK-OWNERS counts
    our-board if serve-connections check-owners then
  again ;
: run-network ( -- ) ['] network-reply network-loop ;

server: network-server run-network
