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

\ ---- A connection. These words are about the one in TCP, so whoever uses them begins with
\ ALONE and sets that. It is not kept while something waits.

0 value tcp
: tcp: ( offset "name" -- ) create , does> @ tcp + ;
  0 tcp: phase
  8 tcp: near-port
 16 tcp: far-address
 24 tcp: far-port
 32 tcp: far-mac
 40 tcp: rings                           \ memory: what has arrived, and what is to be sent
 48 tcp: broken                          \ why it ended, or 0
 56 tcp: closing                         \ whether our program has closed it
 64 tcp: finished-at                     \ when the other side had all, including our end

\ Sending. These are numbers of bytes, in this order.
 72 tcp: confirmed                       \ the first that the other side has not confirmed
 80 tcp: send-next
 88 tcp: sent-end                        \ after the last that was ever sent
 96 tcp: put-end                         \ after the last that the program gave us
104 tcp: far-window                      \ how many the other side has room for
112 tcp: far-size                        \ how many it takes in one segment
120 tcp: allowed                         \ how many the network seems to have room for
128 tcp: careful-from                    \ from there on, that grows more slowly
136 tcp: repeats                         \ how often the same number was confirmed
144 tcp: repair-end                      \ until this is confirmed, we fill gaps
152 tcp: gap?                            \ whether to send the first one again now

\ Time
160 tcp: due                             \ when to send again, or 0
168 tcp: tries
176 tcp: patience                        \ how long to wait, in ms
184 tcp: usual-time                      \ for an answer, times 8; or 0
192 tcp: usual-change                    \ how much that varies, times 4
200 tcp: timing                          \ whether we measure one now:
208 tcp: timed                           \ until this number is confirmed
216 tcp: timed-from

\ Receiving
224 tcp: receive-next
232 tcp: taken                           \ the first that the program still needs
240 tcp: held                            \ how many it reads now
248 tcp: window-end                      \ we have said that there is room up to here
256 tcp: owe-answer                      \ whether we have to confirm something
264 tcp: early-start                     \ a part that came before the ones in front of it
272 tcp: early-end
280 tcp: they-ended                      \ whether we have received all, and their end
288 constant connection-size

\ The phases. An ended one is kept until the program closes it, and a
\ lingering one for a while, in case the other side repeats its end.
0 constant unused   1 constant asking   2 constant connected   3 constant ended   4 constant lingering

\ Why it ended
1 constant refused   2 constant no-answer   3 constant cut-off

16 constant max-connections
create connections max-connections connection-size * allot
connections max-connections connection-size * erase
: connection ( n -- connection ) connection-size * connections + ;
: find-connection ( near-port far-port far-address -- connection | 0 )
  max-connections 0 do
    i connection to tcp
    phase @ if
      dup far-address @ =  2 pick far-port @ = and  3 pick near-port @ = and if
        2drop drop tcp unloop exit then
    then
  loop 2drop drop 0 ;

\ ---- Memory. There are two rings. A byte has its place by its number, which works
\ because the size is a power of two. A window of 32 KiB is 23 frames, and the card has memory
\ for 32, so one connection cannot send us more than we can take.

32768 constant ring-size
ring-size 2* 4096 / constant ring-pages
: receive-ring ( -- address ) rings @ ;
: send-ring    ( -- address ) rings @ ring-size + ;

0 value ring  0 value ring-move
: ring-part ( length number -- address length ) \ as much as there is in one piece
  ring-size 1- and  dup ring + -rot  ring-size swap - min ;
: move-ring ( address length number ring xt -- ) \ xt has ( address in-ring length -- )
  to ring-move to ring
  begin over while
    2dup ring-part >r  3 pick swap r@ ring-move execute
    swap r@ -  swap r@ +  rot r> + -rot
  repeat 2drop drop ;
: into-ring ( address length number ring -- ) ['] move move-ring ;
: move-back ( to from length -- ) >r swap r> move ;
: out-of-ring ( address length number ring -- ) ['] move-back move-ring ;

: free-rings ( -- ) rings @ ?dup if ring-pages free-pages  0 rings ! then ;
: release-connection ( -- ) free-rings  unused phase ! ;
: break-off ( why -- ) \ the program hears of it when it uses the connection
  broken !  closing @ if release-connection else ended phase ! then ;

\ ---- Segments

 2 offset: segment-to
 4 offset: segment-number
 8 offset: segment-confirms
12 offset: segment-flags                 \ and, in the first 4 bits, the size of the header
14 offset: segment-window
16 offset: segment-checksum
20 constant segment-header
 1 constant flag-end   2 constant flag-start   4 constant flag-reset
 8 constant flag-push  16 constant flag-confirm

1460 constant max-segment                \ so that it fits in a frame
536 constant default-size                \ if the other side does not say

\ The room we tell grows in steps, or we would get many tiny segments.
: free-until ( -- number ) taken @ ring-size seq+ ;
: update-window ( -- )
  free-until dup window-end @ seq- max-segment < if drop else window-end ! then ;
: window ( -- n ) window-end @ receive-next @ seq- ;

: put-header ( confirms number flags -- )
  ip-data segment-header erase
  segment-header 10 lshift or ip-data segment-flags net-w!
  ip-data segment-number net-l!  ip-data segment-confirms net-l! ;
: start-segment ( number flags -- )
  far-address @ protocol-tcp far-mac start-packet
  >r >r  receive-next @ r> r> put-header
  near-port @ ip-data net-w!  far-port @ ip-data segment-to net-w!
  update-window  window ip-data segment-window net-w!
  false owe-answer ! ;
: finish-segment ( length -- ) \ with the header
  packet ip-data 2 pick protocol-tcp data-sum ip-data segment-checksum w!  send-packet ;

: send-answer ( -- ) \ confirms what we have
  room? if sent-end @ flag-confirm start-segment segment-header finish-segment
  else true owe-answer ! then ;
: send-reset ( -- )
  sent-end @ flag-reset flag-confirm or start-segment segment-header finish-segment ;
