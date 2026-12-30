\ UDP: single messages between programs. Which program a message is for depends on a number,
\ the port. Messages can get lost.
\
\ OPEN-UDP returns a socket, which collects what arrives for its port. Close it at the end,
\ also after an error, or it stays open.

\ Numbers that others cannot guess easily, so that they cannot answer in place of the one that was
\ asked. This is not good enough for secrets.
variable random-state
: random ( -- n ) \ 32 bits
  alone cycles random-state +!  random-state 8 checksum dup random-state +! ;

8 constant max-sockets
structure
  cell: socket-port                      \ 0 if it is not open
  cell: socket-memory
  cell: socket-in                        \ how many messages were put in and taken out;
  cell: socket-out                       \ these count up forever
  cell: socket-held                      \ whether a program still reads the last one
end-structure socket-size
max-sockets socket-size table: socket
8 constant max-waiting                   \ messages in a socket; more are lost
4 constant socket-pages
1472 constant max-message
structure
  cell: message-length
  cell: message-from
  cell: message-port
  max-message bytes: message-text
drop

: find-socket { port -- socket | 0 }
  max-sockets 0 do
    i socket socket-port @ port = if i socket exit then
  loop 0 ;
: free-port ( -- port ) begin random 16384 mod 49152 + dup find-socket while drop repeat ;
: open-udp ( port -- socket ) \ or 0 for any port
  undisturbed ?dup 0= if free-port then { port | new }
  port 1 65536 within 0= abort" a port is a number up to 65535"
  port find-socket abort" that port is in use already"
  0 find-socket to new  new 0= abort" too many sockets are open"
  socket-pages pages dup 0= abort" there is no memory for a socket"
  new socket-size erase  new socket-memory !  port new socket-port !  new ;
: check-open ( socket -- socket )
  dup socket-port @ 0= abort" that socket is not open" ;
: close-udp ( socket -- )
  undisturbed check-open  dup socket-memory @ socket-pages free-pages
  0 swap socket-port ! ;

: message ( n socket -- message )
  socket-memory @ swap max-waiting mod socket-pages 4096 * max-waiting / * + ;
: waiting ( socket -- n ) dup socket-in @ swap socket-out @ - ;
: release ( socket -- ) \ the message that was received last
  dup socket-held @ if 1 over socket-out +!  false swap socket-held ! else drop then ;
: arrived? ( socket -- socket flag ) dup waiting 0> ;

: take ( socket -- text length address port )
  alone { socket | taken }
  true socket socket-held !  socket socket-out @ socket message to taken
  taken message-text  taken message-length @  taken message-from @  taken message-port @ ;

\ The text stays there until the next RECEIVE-UDP or CLOSE-UDP.
: receive-udp ( ms socket -- text length address port true | false )
  check-open dup release
  swap ['] arrived? swap wait-until if take true else drop false then ;

\ ---- The messages in packets

structure
  w: udp-from
  w: udp-to
  w: udp-length                          \ with this header
  w: udp-checksum
end-structure udp-header

: put-message { socket | new -- } \ the one that has arrived
  socket waiting max-waiting >= if exit then
  socket socket-in @ socket message to new
  from-address new message-from !  in-data net-w@ new message-port !
  in-data udp-length net-w@ udp-header - new message-length !
  in-data udp-header + new message-text new message-length @ move
  1 socket socket-in +! ;
: handle-udp ( -- )
  in-length udp-header < if exit then
  in-data udp-length net-w@ { length }   \ there can be zeros after it
  length udp-header <  length in-length > or  length max-message udp-header + > or if exit then
  in-data udp-checksum w@ if
    in-packet in-data length protocol-udp data-sum if exit then
  then
  in-data udp-to net-w@ ?dup if find-socket ?dup if put-message then then ;

: send-message ( text length address port socket mac -- )
  alone { text length address port socket mac }
  address protocol-udp mac start-packet
  socket socket-port @ put-w  port put-w  length udp-header + put-w  0 put-w
  text length put-bytes
  protocol-udp put-sum ?dup 0= if $ffff then     \ 0 would mean that there is none
  ip-data udp-checksum w!  send-packet ;
: check-message ( length -- )
  max-message u> abort" that is too long for one message" ;
