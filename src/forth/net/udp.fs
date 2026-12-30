\ UDP: single messages between programs. Which program a message is for depends on a number,
\ the port. Messages can get lost.
\
\ OPEN-UDP returns a socket, which collects what arrives for its port. Close it at the end,
\ also after an error, or it stays open.

\ Numbers that others cannot guess easily, so that they cannot answer in place of the one we
\ have asked. This is not good enough for secrets.
variable random-state
: random ( -- n ) \ 32 bits
  alone cycles random-state +!  random-state 8 checksum dup random-state +! ;

8 constant max-sockets
40 constant socket-size
create sockets max-sockets socket-size * allot
sockets max-sockets socket-size * erase
 0 offset: socket-port                   \ 0 if it is not open
 8 offset: socket-memory
16 offset: socket-in                     \ how many messages were put in and taken out;
24 offset: socket-out                    \ these count up forever
32 offset: socket-held                   \ whether somebody still reads the last one
8 constant max-waiting                   \ messages in a socket; more are lost
4 constant socket-pages
1472 constant max-message
 8 offset: message-from
16 offset: message-port
24 offset: message-text

: socket ( n -- socket ) socket-size * sockets + ;
: find-socket ( port -- socket | 0 )
  max-sockets 0 do
    dup i socket socket-port @ = if drop i socket unloop exit then
  loop drop 0 ;
: free-port ( -- port ) begin random 16384 mod 49152 + dup find-socket while drop repeat ;
: open-udp ( port -- socket ) \ or 0 for any port
  undisturbed ?dup 0= if free-port then
  dup 1 65536 within 0= abort" a port is a number up to 65535"
  dup find-socket abort" that port is in use already"
  0 find-socket dup 0= abort" too many sockets are open"
  socket-pages pages dup 0= abort" there is no memory for a socket"      \ port socket memory
  over socket-size erase  over socket-memory !  tuck socket-port ! ;
: check-open ( socket -- socket )
  dup socket-port @ 0= abort" that socket is not open" ;
: close-udp ( socket -- )
  undisturbed check-open  dup socket-memory @ socket-pages free-pages
  0 swap socket-port ! ;

: message ( n socket -- address )
  socket-memory @ swap max-waiting mod socket-pages 4096 * max-waiting / * + ;
: waiting ( socket -- n ) dup socket-in @ swap socket-out @ - ;
: release ( socket -- ) \ the message that was received last
  dup socket-held @ if 1 over socket-out +!  false swap socket-held ! else drop then ;
: arrived? ( socket -- socket flag ) dup waiting 0> ;

: take ( socket -- text length address port )
  alone true over socket-held !  dup socket-out @ swap message
  dup message-text swap  dup @ swap  dup message-from @ swap message-port @ ;

\ The text stays there until the next RECEIVE-UDP or CLOSE-UDP.
: receive-udp ( ms socket -- text length address port true | false )
  check-open dup release
  swap ['] arrived? swap wait-until if take true else drop false then ;

\ ---- The messages in packets. The checksum is also over a part of the header of IP.

 2 offset: udp-to
 4 offset: udp-length                    \ with this header
 6 offset: udp-checksum
 8 constant udp-header
: udp-sum ( packet udp length -- checksum )
  dup swap-bytes protocol-udp swap-bytes + >r rot ip-from 8 r> -rot add-up
  -rot add-up finish-sum ;

: put-message ( socket -- ) \ the one that has arrived
  dup waiting max-waiting >= if drop exit then
  dup socket-in @ over message
  in-data udp-length net-w@ udp-header - over !
  from-address over message-from !  in-data net-w@ over message-port !
  in-data udp-header +  over message-text  rot @ move
  1 swap socket-in +! ;
: handle-udp ( -- )
  in-length udp-header < if exit then
  in-data udp-length net-w@  dup udp-header <  over in-length > or
  over max-message udp-header + > or if drop exit then
  in-data udp-checksum w@ if
    in-packet in-data 2 pick udp-sum if drop exit then
  then drop
  in-data udp-to net-w@ ?dup if find-socket ?dup if put-message then then ;

: send-message ( text length address port socket mac -- )
  alone 3 pick protocol-udp rot start-packet
  socket-port @ ip-data net-w!  ip-data udp-to net-w!  drop
  tuck ip-data udp-header + swap move    \ length
  udp-header + dup ip-data udp-length net-w!  0 ip-data udp-checksum w!
  packet ip-data 2 pick udp-sum ?dup 0= if $ffff then    \ 0 would mean that there is none
  ip-data udp-checksum w!  send-packet ;
: check-message ( length -- )
  max-message u> abort" that is too long for one message" ;
