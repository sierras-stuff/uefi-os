\ TCP connections. The other side is tools/testing/test_tcp.py, which behaves differently at each port, and
\ collects the mistakes of the OS. The messages to port 9 with "tcp-" are for it.
net-words internals system-words internals
\ These run in the process of the server.
: count-used 0 ['] connection room-of 0 do i connection to tcp phase @ dup unused <> swap lingering <> and if 1+ then loop ;
: be-patient ( handle -- ) handle-place 2/ connection to tcp 240000 usual-time ! 0 usual-change ! new-patience ;
test-network  need-network
0 value s  0 open-udp to s
: get ( -- text length ) 2000 s receive-udp if 2drop else s" nothing" then ;
: order ( text length -- text length ) gateway 9 s send-udp get ;
: fine? ( -- flag ) s" tcp-wrong?" order s" nothing wrong" text= ;
: open ( port -- connection ) gateway swap open-tcp ;

\ Reads all until the end, and compares it with what byte N should be, from N> on.
0 value c  0 value bad  0 value amount
: pattern ( n -- byte ) 7 * 255 and ;
: check-part ( text length -- ) bounds ?do i c@ amount pattern <> if 1 +to bad then 1 +to amount loop ;
: some ( -- length ) 20000 c receive-tcp 0= abort" nothing came" tuck check-part ;
: all ( -- bad amount ) 0 to bad 0 to amount begin some 0= until bad amount ;
: until-amount ( n -- bad amount ) 0 to bad 0 to amount begin dup amount > while some drop repeat drop bad amount ;
create data 100000 allot  : fill-data 100000 0 do i pattern data i + c! loop ;  fill-data

\ In use, not counting those that are only kept for a while after the end
: in-use ( -- n ) ['] count-used there@ ;
: all-closed ( -- flag ) 500 0 do in-use 0= if true unloop exit then 10 ms loop false ;
variable before

\ The numbers of the bytes go on with 0 after the last one.
T{ $fffffffe 5 seq+ 3 $fffffffe seq- $fffffffe 3 seq- -> 3 5 -5 }T

\ A short text, and the end of it. After that, there is only the end.
T{ pages-free before ! 13 open to c -> }T
\ It arrives in two parts, because the number 0 is the start of the memory for it.
cr 2000 c receive-tcp . type cr
\ expect: -1 hello from port
T{ 2000 c receive-tcp rot drop -> 4 true }T
T{ 2000 c receive-tcp rot drop 2000 c receive-tcp rot drop -> 0 true 0 true }T
T{ c close-tcp all-closed before @ pages-free - ring-pages < s" tcp-how?" order s" closed" text= -> true true true }T
c close-tcp
\ expect: error: that connection is not open
s" x" c send-tcp
\ expect: error: that connection is not open
10 c receive-tcp
\ expect: error: that connection is not open

\ What is sent comes back. A time that is over is no error.
T{ 7 open to c 20 c receive-tcp -> false }T
T{ s" abc" c send-tcp 2000 c receive-tcp drop s" abc" text= -> true }T
T{ data 0 c send-tcp 20 c receive-tcp -> false }T
T{ data 20000 c send-tcp 20000 until-amount -> 0 20000 }T
T{ c close-tcp all-closed fine? -> true true }T

\ Much more than there is memory for, in both directions
T{ 19 open to c all c close-tcp -> 0 100000 }T
: send-all ( -- ) data 100000 c send-tcp ;
T{ 7 open to c ' send-all start-task 100000 until-amount rot finish c close-tcp -> 0 100000 }T

\ Closing does not lose what was sent just before. What comes back after that is refused. It is more than
\ there is memory for, so not all of it can arrive before.
T{ 7 open to c data 60000 c send-tcp c close-tcp all-closed -> true }T
T{ s" tcp-how?" order s" reset" text= s" tcp-got?" order s" 60000" text= -> true true }T

\ The same without waiting. Whether it is refused is only known later.
: try-until-open ( port -- connection ) begin gateway over try-open 0= while 1 ms repeat nip ;
: until-connected ( connection -- ) begin dup connected? 0= while 1 ms repeat drop ;
T{ 7 try-until-open to c c until-connected 0 c receive-tcp c close-tcp -> false }T
T{ 81 try-until-open to c c ' until-connected catch nip c close-tcp -> -1 }T
\ expect: error: nothing listens at that port

\ When there is no connection
81 open
\ expect: error: nothing listens at that port
70000 open
\ expect: error: a port is a number up to 65535
$ffffffff 80 open-tcp
\ expect: error: that is not the address of one computer
s" 10.9.0.99" find-address 80 open-tcp
\ expect: error: nobody answers at that address
T{ s" tcp-starts?" order 2drop 2 ' connect-tries there! -> }T
4 open
\ expect: error: that computer does not answer
T{ 5 ' connect-tries there! s" tcp-starts?" order s" 2" text= in-use -> true 0 }T

\ The other side breaks off. What had arrived can still be read, so only then it is an error.
T{ 5 open to c s" x" c send-tcp -> }T
2000 c receive-tcp
\ expect: error: the other side has cut the connection off
s" x" c send-tcp
\ expect: error: the other side has cut the connection off
T{ c close-tcp in-use -> 0 }T

\ Parts in the wrong order, each sent only once, and with some bytes twice
T{ 20 open to c 100 ms 2000 c receive-tcp drop s" one two three " text= c close-tcp all-closed -> true true }T

\ The other side has no room at first, and never says when it has. So the OS has to ask.
T{ 6 open to c data 9000 c send-tcp 9000 until-amount c close-tcp all-closed fine? -> 0 9000 true true }T

\ One lost segment is sent again when the others are confirmed, long before the time is over.
: very-patient ( connection -- ) 1 0 ['] be-patient there ;
T{ 7 open to c c very-patient data 2000 c send-tcp 2000 until-amount c very-patient -> 0 2000 }T
T{ s" tcp-lose 1" order 2drop uptime data 9000 c send-tcp 9000 until-amount rot uptime swap - 5000 < -> 0 9000 true }T
T{ c close-tcp all-closed -> true }T

\ If the last one is lost, only the time helps.
T{ 7 open to c s" tcp-lose 2" order 2drop data 100 c send-tcp 100 until-amount c close-tcp -> 0 100 }T

\ A network that loses, repeats, damages and delays 4 of 100 segments each, in both directions
T{ all-closed s" tcp-trouble 4" order 2drop -> true }T
T{ 19 open to c all c close-tcp all-closed -> 0 100000 true }T
T{ 7 open to c data 30000 c send-tcp 30000 until-amount c close-tcp all-closed -> 0 30000 true }T
T{ s" tcp-trouble 0" order 2drop fine? -> true }T

\ Wrong segments, some of them made to break the connection. It goes on as if nothing had come.
T{ 7 open to c data 10 c send-tcp 10 until-amount s" tcp-bad" order 2drop -> 0 10 }T
T{ 50 c receive-tcp data 5000 c send-tcp 5000 until-amount fine? -> false 0 5000 true }T
T{ c close-tcp all-closed -> true }T

network-server server-process @ constant same-server
\ Random segments. The connection may break, and everything else has to go on. Afterwards the two do
\ not agree on what was sent, so the other side has to forget it.
T{ 7 open to c s" tcp-random 2000" order 2drop 300 ms s" tcp-forget" order 2drop c close-tcp all-closed network-server server-process @ same-server = -> true true }T
T{ s" tcp-wrong?" order nip 0<> -> true }T
T{ 13 open to c 2000 c receive-tcp nip nip 50 ms c close-tcp all-closed -> true true }T

\ The other side does not end. The OS waits for a while, and then tells it.
T{ 1000 ' wait-for-end there! 8 open to c c close-tcp 200 ms in-use -> 1 }T
T{ all-closed 10000 ' wait-for-end there! s" tcp-how?" order s" reset" text= -> true true }T

\ Any number can be open, also sockets beside them. Those that have ended make room when it is needed.
40 constant how-many
create many how-many cells allot
: open-many how-many 0 do 7 open many i cells + ! loop ;
: use-many how-many 0 do many i cells + @ to c data 100 c send-tcp 100 until-amount 100 = swap 0= and and loop ;
: close-many how-many 0 do many i cells + @ close-tcp loop ;
T{ open-many true use-many -> true }T
: open-udps 0 how-many 0 do 0 open-udp dup many i cells + ! handle-place max loop ;
: close-udps how-many 0 do many i cells + @ close-udp loop ;
T{ close-many all-closed open-many true use-many close-many all-closed -> true true true }T
T{ open-udps 2/ how-many 1- < close-udps -> false }T

\ Ctrl-C while it waits for an answer leaves nothing behind.
cr ." waiting" cr
\ until: waiting
4 open
\ wait: 0.5
\ press: ctrl-c
\ until: stopped
T{ in-use -> 0 }T

\ Memory comes back, and the other side has none left either. The task above and the server may have needed
\ a page table for a place in memory. That stays, but it is much less than a connection has.
T{ before @ pages-free - ring-pages < -> true }T
T{ s" tcp-open?" order s" 0" text= -> true }T
T{ fine? -> true }T
s close-udp
normal-network
default-words
