\ What the server for the network can ask the kernel for: its card, and an exchange of frames. The words of
\ the server for that are in user/net/frames.fs, and the memory that both use is in common/net/frames.fs.
\
\ The card makes no interrupts. The kernel looks into the rings instead, whenever something calls SCHEDULE,
\ and at least every millisecond.

0 value arrived  0 value read            \ frames that the card has filled, and that the server is done with
0 value written  0 value gone            \ frames that the server wants to send, and that the card has sent
0 value wake-time                        \ when the server wants to go on, even if nothing comes

: check-network ( -- server )
  caller-server dup server-network @ 0= abort" this server may not use the network card" ;
: check-card ( -- ) card-user caller <> abort" the network card is not started" ;

: open-card ( -- address ) true abort" only the server for the network can use the card" ;
: open-card-for ( -- address )
  check-network  dup server-process @ card-user = if drop board exit then
  start-card  0 to arrived  0 to read  0 to written  0 to gone  need-server-task  board ;
0 1 ' open-card-for service-by open-card

: frame-waiting? ( -- flag ) receive-queue returned-count arrived $ffff and <> ;
\ Notes on the board what the card has done.
: look-at-card ( -- )
  begin frame-waiting? while
    arrived receive-queue returned-frame
    dup l@ queue-length mod  arrived board arrival !
    4 + l@ frame-room min before-frame - 0 max  arrived board arrival cell+ !
    1 +to arrived
  repeat
  written  written send-queue returned-count count-  - to gone
  arrived board board-arrived !  gone board board-gone ! ;

\ The server says up to which frame it has read, and up to which one it has written. Saying the same again
\ changes nothing.
: take-back ( new-read -- ) \ gives the card the room of what was read
  dup read = if drop exit then
  begin read over < while
    read receive-queue returned-frame l@ queue-length mod receive-queue give  1 +to read
  repeat drop  0 receive-bell w! ;
: send-written ( new-written -- )
  dup written = if drop exit then
  begin written over < while
    written board send-length @ 0 max frame-room before-frame - min  before-frame +
    written queue-length mod send-queue slot-of slot-length l!
    written queue-length mod send-queue give  1 +to written
  repeat drop  1 send-bell w! ;
: check-counts { new-written new-read -- }
  new-read read - 0 arrived read - 1+ within 0=
  new-written gone - 0 queue-length 1+ within 0= or  new-written written < or
  abort" the server for the network has lost count" ;

\ Exchanges frames, and waits for a message, for a frame, or until this time. Returns whether there is a
\ message.
: wait-frames ( written read time -- message? ) open-card 2drop drop ;
: wait-frames-for { new-written new-read time -- message? }
  check-network drop  check-card
  look-at-card  new-written new-read check-counts
  new-read take-back  new-written send-written
  message?-for if true exit then
  arrived read <>  uptime time < 0= or if false exit then
  time to wake-time  caller drop-old  not-yet ;
3 1 ' wait-frames-for service-by wait-frames

\ For the task that lets servers go on
: network-event? ( -- flag )
  card-user 0= if false exit then  frame-waiting?  uptime wake-time < 0= or ;

: network-ended ( process -- ) card-user = card-user 0<> and if stop-card then ;
' network-ended when-process-ends
