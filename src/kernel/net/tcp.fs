\ TCP: connections, in which nothing gets lost and everything arrives in order.
\
\ Each byte has a number. The other side says up to which one it has everything, and what it
\ does not confirm is sent again. A program only puts text in the memory of a connection, or
\ takes it from there. All the rest is done by the task of the network:
\   tcp.fs          this file: a connection, and the parts (segments) that are sent for it
\   tcp-send.fs     what to send, and when to send it again
\   tcp-receive.fs  what arrives
\   connect.fs      the words for programs

\ The numbers have 32 bits, and go on with 0 after the last one. So of two numbers, the later
\ one is the one that is less than half of the way ahead.
: seq+ ( number n -- number ) + $ffffffff and ;
: seq- ( a b -- n ) - $ffffffff and $80000000 xor $80000000 - ;

\ ---- A connection. These words are about the one in TCP, so words that use them begin with ALONE
\ and set it. It is not kept while something waits.

0 value tcp
: tcp: ( offset "name" -- offset ) dup ['] tcp >body part-of: cell+ ;
structure
  tcp: phase
  tcp: near-port
  tcp: far-address
  tcp: far-port
  tcp: far-mac
  tcp: rings                             \ memory: what has arrived, and what is to be sent
  tcp: broken                            \ why it ended, or 0
  tcp: closing                           \ whether the program has closed it
  tcp: finished-at                       \ when the other side had all, including the end
  \ Sending. These are numbers of bytes, in this order.
  tcp: confirmed                         \ the first that the other side has not confirmed
  tcp: send-next
  tcp: sent-end                          \ after the last that was ever sent
  tcp: put-end                           \ after the last that the program has given
  tcp: far-window                        \ how many the other side has room for
  tcp: far-size                          \ how many it takes in one segment
  tcp: allowed                           \ how many the network seems to have room for
  tcp: careful-from                      \ from there on, that grows more slowly
  tcp: repeats                           \ how often the same number was confirmed
  tcp: repair-end                        \ until this is confirmed, gaps are filled
  tcp: gap?                              \ whether to send the first one again now
  \ Time
  tcp: due                               \ when to send again, or 0
  tcp: tries
  tcp: patience                          \ how long to wait, in ms
  tcp: usual-time                        \ for an answer, times 8; or 0
  tcp: usual-change                      \ how much that varies, times 4
  tcp: timing                            \ whether one is measured now:
  tcp: timed                             \ until this number is confirmed
  tcp: timed-from
  \ Receiving
  tcp: receive-next
  tcp: taken                             \ the first that the program still needs
  tcp: held                              \ how many it reads now
  tcp: window-end                        \ the other side was told of room up to here
  tcp: owe-answer                        \ whether something has to be confirmed
  tcp: early-start                       \ a part that came before the ones in front of it
  tcp: early-end
  tcp: they-ended                        \ whether all has arrived, and their end
end-structure connection-size

\ The phases. An ended one is kept until the program closes it, and a
\ lingering one for a while, in case the other side repeats its end.
0 enum: unused asking connected ended lingering

\ Why it ended
1 enum: refused no-answer cut-off

16 constant max-connections
max-connections connection-size table: connection
: find-connection { near far address -- connection | 0 }
  max-connections 0 do
    i connection to tcp
    phase @ if
      far-address @ address =  far-port @ far = and  near-port @ near = and if tcp exit then
    then
  loop 0 ;

\ ---- Memory. There are two rings. A byte has its place by its number, which works
\ because the size is a power of two. A window of 32 KiB is 23 frames, and the card has memory
\ for 32, so one connection cannot send more than the OS can take.

32768 constant ring-size
ring-size 2* 4096 / constant ring-pages
: receive-ring ( -- address ) rings @ ;
: send-ring    ( -- address ) rings @ ring-size + ;

: ring-part { length number ring -- address length } \ as much as there is in one piece
  number ring-size 1- and to number
  ring number +  ring-size number - length min ;
: move-ring { address length number ring xt | part -- } \ xt: address in-ring length --
  begin length while
    address  length number ring ring-part dup to part  xt execute
    part +to address  part negate +to length  part +to number
  repeat ;
: into-ring ( address length number ring -- ) ['] move move-ring ;
: move-back ( to from length -- ) >r swap r> move ;
: out-of-ring ( address length number ring -- ) ['] move-back move-ring ;

: free-rings ( -- ) rings @ ?dup if ring-pages free-pages  0 rings ! then ;
: release-connection ( -- ) free-rings  unused phase ! ;
: break-off ( why -- ) \ the program hears of it when it uses the connection
  broken !  closing @ if release-connection else ended phase ! then ;

\ ---- Segments

structure
  w: segment-from
  w: segment-to
  l: segment-number
  l: segment-confirms
  w: segment-flags                       \ and, in the first 4 bits, the size of the header
  w: segment-window
  w: segment-checksum
  w: segment-urgent                      \ not used
end-structure segment-header
 1 constant flag-end   2 constant flag-start   4 constant flag-reset
 8 constant flag-push  16 constant flag-confirm

1460 constant max-segment                \ so that it fits in a frame
536 constant default-size                \ if the other side does not say

\ The room that the other side is told grows in steps, or it would send many tiny segments.
: free-until ( -- number ) taken @ ring-size seq+ ;
: update-window ( -- )
  free-until dup window-end @ seq- max-segment < if drop else window-end ! then ;
: window ( -- n ) window-end @ receive-next @ seq- ;

: put-header { near far number confirms size flags window -- }
  near put-w  far put-w
  number put-l  confirms put-l
  size 10 lshift flags or put-w  window put-w
  0 put-w  0 put-w ;                     \ no checksum yet, and nothing urgent
: start-segment { number confirms size flags -- }
  far-address @ protocol-tcp far-mac start-packet
  update-window
  near-port @ far-port @ number confirms size flags window put-header
  false owe-answer ! ;
: start-usual ( number flags -- ) \ most segments confirm, and have no options
  >r receive-next @ segment-header r> flag-confirm or start-segment ;
: finish-segment ( -- )
  protocol-tcp put-sum ip-data segment-checksum w!  send-packet ;

: send-answer ( -- ) \ confirms what has arrived
  room? if sent-end @ 0 start-usual finish-segment else true owe-answer ! then ;
: send-reset ( -- ) sent-end @ flag-reset start-usual finish-segment ;
