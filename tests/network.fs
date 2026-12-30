\ The network. Only the computer 10.9.0.1 of tools/test_network.py is on the other side, which
\ also does what the messages to its port 9 say.

\ Addresses as text
T{ s" 10.9.0.77" text>address s" 255.255.255.255" text>address -> $0a09004d true $ffffffff true }T
T{ s" 1.2.3" text>address s" 1.2.3.4.5" text>address s" 1.2.3.256" text>address -> false false false }T
T{ s" 1..2.3" text>address s" 1.2.3." text>address s" a.b.c.d" text>address s" " text>address -> 0 0 0 0 }T
hex cr $0a09004d .address decimal cr
\ expect: 10.9.0.77

\ Nothing is sent before something needs the network. Then DHCP gives the OS an address.
net-words internals
T{ card-works network-task our-address -> false 0 0 }T
network
\ expect: address       10.9.0.77
\ expect: network mask  255.255.255.0
\ expect: gateway       10.9.0.1
\ expect: name server   10.9.0.1
\ expect: network card  52:54:00:12:34:56
T{ card-works network-alive? 68 find-socket -> true true 0 }T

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
: open-sockets 0 max-sockets 0 do i socket socket-port @ if 1+ then loop ;
T{ open-sockets -> 0 }T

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

\ An address stands for the name that belongs to it. The server can come first or last, and
\ what follows is the next command.
dig 10.9.0.1
\ expect:   1.0.9.10.in-addr.arpa.  60 s  PTR  gate.test.
dig @10.9.0.1 gate.test 1 2 + cr .
\ expect: 3  ok
dig gate.test a @gate.test cr dns-server .address ." !" cr
\ expect: 10.9.0.1!
hex dig dig.test mx base @ decimal cr .
\ expect: 16  ok

\ When there is nothing, and when the answer is wrong
dig missing.test
\ expect: there is no such name
dig nothing.test
\ expect: nothing of this kind is known about that name
dig refused.test
\ expect: the name server refuses to answer
dig long.test
\ expect: There is more, but it does not fit in one message.
dig circle.test
\ expect: error: the name server sent something wrong
dig short.test
\ expect: error: the name server sent something wrong
dig
\ expect: error: say which computer: its name or address
T{ open-sockets dns-user -> 0 0 }T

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
T{ s release s" many 12" order 100 ms s waiting -> 8 }T
T{ get s" message 0" text= get s" message 1" text= s waiting -> true true 7 }T
: rest 0 begin 0 s receive-udp while 2drop 2drop 1+ repeat ;
T{ rest -> 6 }T
T{ s socket-port @ ' open-udp catch nip -> -1 }T
\ expect: error: that port is in use already
T{ 70000 ' open-udp catch nip -> -1 }T
\ expect: error: a port is a number up to 65535

\ Others can ask the OS, with any size that fits in a frame.
T{ s" echo 56" order get s" echo is right" text= s" echo 1472" order get s" echo is right" text= -> true true }T
T{ s" echo 0" order get s" echo is right" text= s" echo 33" order get s" echo is right" text= -> true true }T

\ What is damaged, cut off, for others, or only a part never arrives.
T{ s" bad" order get s" the good one" text= 50 ms s waiting -> true 1 }T
T{ rest -> 0 }T

\ Frames with random damage. Afterwards everything still works.
s" random 1500" order 400 ms
T{ rest drop network-alive? gateway echo nip -> true true }T

\ The first frames get lost. ARP asks again.
T{ 0 gateway find-neighbour neighbour-time ! s" lose 1" order -> }T
T{ 0 gateway find-neighbour neighbour-address ! gateway echo nip -> true }T

\ More frames than there is memory for at a time, in both directions
: many-echoes 0 300 0 do gateway echo if drop 1+ then loop ;
T{ many-echoes -> 300 }T
: flood 200 0 do big 1000 gateway 9999 s send-udp loop ;
T{ flood gateway echo nip -> true }T

\ When half of the time is over, it asks to keep the address, and gets a new one at the end.
T{ uptime 1- to renew-at need-network renew-at uptime - 1700000 > our-address -> true $0a09004d }T
T{ uptime 1- to lease-end need-network lease-end uptime - 3500000 > our-address -> true $0a09004d }T

\ Another task can use the network at the same time.
variable others  0 others !
: other-task 0 open-udp 50 0 do s" x" gateway 7 4 pick send-udp 1000 over receive-udp if 2drop 2drop 1 others +! then loop close-udp ;
T{ ' other-task start-task many-echoes swap finish others @ -> 300 50 }T

\ An address without DHCP
T{ $0a090050 $ffffff00 0 0 use-address gateway our-address -> 0 $0a090050 }T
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
default-words
