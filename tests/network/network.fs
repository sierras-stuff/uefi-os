\ The network. Only the computer 10.9.0.1 of tools/testing/test_network.py is on the other side, which
\ also does what the messages to its port 9 say.

\ Addresses as text
T{ s" 10.9.0.77" text>address s" 255.255.255.255" text>address -> $0a09004d true $ffffffff true }T
T{ s" 1.2.3" text>address s" 1.2.3.4.5" text>address s" 1.2.3.256" text>address -> false false false }T
T{ s" 1..2.3" text>address s" 1.2.3." text>address s" a.b.c.d" text>address s" " text>address -> 0 0 0 0 }T
hex cr $0a09004d .address decimal cr
\ expect: 10.9.0.77

\ Nothing is sent before something needs the network. Then DHCP gives the OS an address.
driver-words internals system-words internals net-words internals
: open-sockets 0 ['] socket room-of 0 do i socket socket-port @ if 1+ then loop ;
: socket-of ( handle -- socket ) handle-place 2/ socket ;
: waiting-in ( handle -- n ) socket-of waiting ;
: port-of ( handle -- port ) socket-of socket-port @ ;
: gate-entry $0a090001 find-neighbour ;
: forget-gate 0 gate-entry neighbour-address ! ;
: miscount ( -- ) 100000 our-board board-written ! ;
: distrust-gate 0 gate-entry neighbour-time ! ;
: crowd ( -- flag )
  60 0 do uptime $0a090100 i + neighbour-for neighbour-asked-at ! loop
  true 60 0 do $0a090100 i + find-neighbour 0<> and loop ;
: strangers ( -- flag ) \ whether they do not make the table grow
  ['] neighbour room-of  100 0 do all-macs $0a090200 i + learn loop  ['] neighbour room-of = ;
test-network
card-driver stop-server
T{ card-driver server-process @ network-server server-process @ -> 0 0 }T
network
\ expect: address       10.9.0.77
\ expect: network mask  255.255.255.0
\ expect: gateway       10.9.0.1
\ expect: name server   10.9.0.1
\ expect: network card  52:54:00:12:34:56
network-server server-process @ constant first-server
T{ card-driver server-process @ 0<> 68 1 1 ' find-socket there -> true 0 }T
' gateway there@ to gateway

\ Names. An answer can have another name first. A question that gets lost is asked again.
host gate.test
\ expect: 10.9.0.1
T{ s" alias.test" find-address s" slow.test" find-address -> gateway gateway }T
T{ s" far.test" find-address -> $c0000205 }T
host missing.test
\ expect: error: there is no computer of that name
host nothing.test
\ expect: error: that name has no address
host cut.test
\ expect: error: the name server sent something wrong
host loop.test
\ expect: error: the name server sent something wrong
host two..dots
\ expect: error: that is not the name of a computer
T{ ' open-sockets there@ -> 0 }T

\ DIG shows what a name server says. The kind can be in small letters, and comes after the name.
dig gate.test
\ expect: answer:
\ expect:   gate.test.  60 s  A  10.9.0.1
dig dig.test. ns
\ expect:   dig.test.  60 s  NS  ns.dig.test.
dig dig.test CNAME
\ expect:   dig.test.  60 s  CNAME  other.test.
dig dig.test soa
\ expect:   dig.test.  60 s  SOA  ns.dig.test. admin.dig.test. 2024 3600 600 86400 60
dig dig.test mx
\ expect:   dig.test.  60 s  MX  10 mail.dig.test.
\ expect:   dig.test.  60 s  MX  20 .
dig dig.test srv
\ expect:   dig.test.  60 s  SRV  1 2 5060 sip.dig.test.
dig dig.test caa
\ expect:   dig.test.  60 s  CAA  0 "issue" "ca.test"
dig strange.test
\ expect:   strange.test.  60 s  type 65  0001ff

\ A text cannot do anything to the screen.
dig dig.test txt
\ expect:   dig.test.  60 s  TXT  "hello" "a b"
\ expect:   dig.test.  60 s  TXT  "\027[2J"

\ The longest row of zeros is left out, but not a single one.
dig dig.test aaaa
\ expect:   dig.test.  60 s  AAAA  2001:db8::1
\ expect:   dig.test.  60 s  AAAA  ::1
\ expect:   dig.test.  60 s  AAAA  ::
\ expect:   dig.test.  60 s  AAAA  2001:0:3:4:5:6:7:0

\ All three lists. The last one also has a fact that is only about the format.
dig dig.test any
\ expect: answer:
\ expect: responsible for this name:
\ expect: also:
\ expect:   ns.dig.test.  60 s  A  10.9.0.77

\ An address stands for the name that belongs to it. The server can come first or last.
dig 10.9.0.1
\ expect:   1.0.9.10.in-addr.arpa.  60 s  PTR  gate.test.
dig @10.9.0.1 gate.test
\ expect:   gate.test.  60 s  A  10.9.0.1
dig gate.test a @gate.test
\ expect:   gate.test.  60 s  A  10.9.0.1
dig gate.test b
\ expect: error: b is not a kind of record

\ When there is nothing, and when the answer is wrong
dig missing.test
\ expect: there is no such name
dig nothing.test
\ expect: nothing of this kind is known about that name
dig refused.test
\ expect: the name server refuses to answer
\ An answer that is too long for a message comes over a connection. This one has almost 64 KiB.
dig long.test txt
\ expect:   long.test.  60 s  TXT  "000xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx"
\ expect:   long.test.  60 s  TXT  "619xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx"
\ If something goes wrong with that, the first part is still shown.
dig long-ends.test
\ expect: error: the connection has ended too early
\ expect:   long-ends.test.  60 s  A  10.9.0.1
\ expect: The answer does not fit in one message, so a part of the answer is missing.
\ expect: The error above has prevented fetching all of the answer over a connection.
dig long-wrong.test
\ expect: error: the name server sent something wrong
dig long-short.test
\ expect: error: the name server sent something wrong
\ Other tasks go on while it waits, and Ctrl-C ends it.
variable ticks
: tick begin 1 ticks +! 1 ms again ;
' tick start-task constant ticking
0 ticks !
dig long-silent.test
\ expect: error: the name server does not answer
T{ ticks @ 1000 > -> true }T
ticking stop-task
cr ." waiting" cr
\ until: waiting
dig long-silent.test
\ wait: 0.5
\ press: ctrl-c
\ until: stopped
dig circle.test
\ expect: error: the name server sent something wrong
dig short.test
\ expect: error: the name server sent something wrong
dig
\ expect: error: say which computer: its name or address
T{ ' open-sockets there@ -> 0 }T

\ Two tasks that ask at the same time get their own answers.
variable right  0 right !
: asker 20 0 do s" far.test" find-address $c0000205 = if 1 right +! then loop ;
: ask-too 20 0 do s" gate.test" find-address gateway = if 1 right +! then loop ;
T{ ' asker start-task ask-too finish right @ -> 40 }T

\ Asking for an echo. What is for another network goes to the gateway.
T{ gateway echo nip s" far.test" find-address echo nip -> true true }T
T{ s" 10.9.0.99" find-address ' echo catch nip -> -1 }T
\ expect: error: nobody answers at that address
ping 10.9.0.77
\ expect: error: that is the address of this computer
ping
\ expect: error: say which computer: its name or address

\ Messages. Port 7 sends back what it gets.
0 value s  0 open-udp to s
create big 1472 allot  : fill-big 1472 0 do i 7 * big i + c! loop ;  fill-big
: get ( -- text length ) 2000 s receive-udp if 2drop else s" nothing" then ;
: order ( text length -- ) gateway 9 s send-udp ;
: hello? 2000 s receive-udp if 7 = >r gateway = >r s" hello" text= r> r> else 0 then ;
T{ s" hello" gateway 7 s send-udp hello? -> true true true }T
T{ big 1472 gateway 7 s send-udp get big 1472 text= big 1471 gateway 7 s send-udp get big 1471 text= -> true true }T
T{ big 0 gateway 7 s send-udp get nip -> 0 }T
T{ 10 s receive-udp -> false }T
T{ big 1473 gateway 7 s ' send-udp catch nip nip nip nip nip -> -1 }T
\ expect: error: that is too long for one message
T{ s" with options" s" options" order get text= -> true }T

\ A socket keeps eight messages, and drops more. A port has only one.
: waiting? ( -- n ) s 1 1 ['] waiting-in there ;
T{ s" many 12" order 100 ms waiting? -> 8 }T
T{ get s" message 0" text= get s" message 1" text= waiting? -> true true 6 }T
: rest 0 begin 0 s receive-udp while 2drop 2drop 1+ repeat ;
T{ rest -> 6 }T
T{ s 1 1 ' port-of there ' open-udp catch nip -> -1 }T
\ expect: error: that port is in use already
T{ 70000 ' open-udp catch nip -> -1 }T
\ expect: error: a port is a number up to 65535

\ Others can ask the OS, with any size that fits in a frame.
T{ s" echo 56" order get s" echo is right" text= s" echo 1472" order get s" echo is right" text= -> true true }T
T{ s" echo 0" order get s" echo is right" text= s" echo 33" order get s" echo is right" text= -> true true }T

\ Processes use the network with the same words. The last one leaves its socket open.
: in-user ( i*x in out xt -- j*x ) process >r r@ ['] in-process catch  r> end-process throw ;
: echo-there ( -- flag )
  0 open-udp { mine } s" from there" $0a090001 7 mine send-udp
  2000 mine receive-udp if 2drop s" from there" text= else false then  mine close-udp ;
T{ 0 1 ' echo-there in-user -> true }T
: found-there ( -- address ) s" far.test" find-address ;
T{ 0 1 ' found-there in-user -> $c0000205 }T
: leaves-open ( -- ) 0 open-udp drop ;
T{ ' open-sockets there@ 0 0 ' leaves-open in-user ' open-sockets there@ swap - -> 1 }T
T{ 2500 ms ' open-sockets there@ -> 1 }T
\ Some words do not wait: the first try only sends a question.
: tries ( text length -- address n ) 0 { text length n } begin text length try-address 0= while 1 +to n 1 ms repeat n ;
T{ s" far.test" tries 0> s" 10.9.0.1" tries -> $c0000205 true gateway 0 }T
T{ uptime s" slow.test" try-address uptime rot - 50 < -> false true }T
\ A socket of the kernel is none for a process.
: steals ( socket -- ) 1 no-data net-close-udp ask-network 2drop drop ;
s 1 0 ' steals in-user
\ expect: error: that socket is not open

\ The driver of the card already works for a server, and takes no other requests.
: ask-card here 0 0 card-driver ask-server nip nip ;
ask-card
\ expect: error: the network card is in use
0 0 ' ask-card in-user
\ expect: error: the network card is in use
\ Requests that make no sense
: ask-badly ( n kind -- ) >r 1 no-data r> ask-network 2drop drop ;
1 99 ask-badly
\ expect: error: the network knows no such request
1 net-send-udp ask-badly
\ expect: error: that request is too short

\ What is damaged, cut off, for others, or only a part never arrives.
T{ s" bad" order get s" the good one" text= 50 ms waiting? -> true 0 }T
T{ rest -> 0 }T

\ Frames with random damage. Afterwards everything still works.
s" random 1500" order 400 ms
T{ rest drop gateway echo nip network-server server-process @ first-server = -> true true }T

\ The first frames get lost. ARP asks again.
T{ 0 0 ' distrust-gate there s" lose 1" order -> }T
T{ 0 0 ' forget-gate there gateway echo nip -> true }T
\ The OS can look for any number of computers, but others cannot fill the memory.
T{ 0 1 ' crowd there 0 1 ' strangers there gateway echo nip -> true true true }T

\ More frames than there is memory for at a time, in both directions
: many-echoes 0 300 0 do gateway echo if drop 1+ then loop ;
T{ many-echoes -> 300 }T
: flood 200 0 do big 1000 gateway 9999 s send-udp loop ;
T{ flood gateway echo nip -> true }T

\ When half of the time is over, it asks to keep the address, and gets a new one at the end.
T{ uptime 1- ' renew-at there! need-network ' renew-at there@ uptime - 1700000 > ' our-address there@ -> true $0a09004d }T
T{ uptime 1- ' lease-end there! need-network ' lease-end there@ uptime - 3500000 > ' our-address there@ -> true $0a09004d }T

\ Another task can use the network at the same time.
variable others  0 others !
: other-task 0 open-udp 50 0 do s" x" gateway 7 4 pick send-udp 1000 over receive-udp if 2drop 2drop 1 others +! then loop close-udp ;
T{ ' other-task start-task many-echoes swap finish others @ -> 300 50 }T

\ An address without DHCP
T{ $0a090050 $ffffff00 0 0 use-address ' gateway there@ ' our-address there@ -> 0 $0a090050 }T
host gate.test
\ expect: error: there is no name server
ping 192.0.2.5
\ expect: error: there is no way to that address
T{ $0a090001 echo nip -> true }T

\ Memory comes back.
s close-udp
T{ pages-free 0 open-udp close-udp pages-free = -> true }T
0 s receive-udp
\ expect: error: that socket is not open
\ The server skips a request of a process that has ended. It would only find that the connection is closed, and
\ report that as an error. ALONE makes sure that the process ends first.
create late-request 12345 , 0 ,          \ a connection, and how much has been read
: ask-and-end ( -- ) late-request 16 net-receive-tcp network-server tell-server ;
: asked-too-late ( -- ) alone 0 0 ['] ask-and-end in-user ;
T{ asked-too-late 100 ms gateway echo nip -> true }T

\ After an error in the server, it starts again, with a new address. What was open is lost.
0 open-udp to s
network-server stop-server
0 s receive-udp
\ expect: error: that socket is not open
T{ gateway echo nip -> true }T
s close-udp
\ expect: error: that socket is not open
\ If it asks for more frames than there are, the driver ends, and the next request starts both again.
0 0 ' miscount there 50 ms
\ expect: error: the server for the network has lost count
\ expect: error: that memory is not shared any more
T{ need-network gateway echo nip -> true }T
normal-network
default-words
