\ Ethernet frames, and ARP, which finds the card that belongs to an address.
\
\ A frame begins with the numbers of two cards (their MAC addresses, 6 bytes), to and from,
\ and what is in it. Networks send the highest byte of a number first, unlike the CPU.

: swap-bytes ( n -- n ) dup 8 rshift 255 and swap 255 and 8 lshift or ;
: net-w@ ( address -- n ) w@ swap-bytes ;
: net-w! ( n address -- ) swap swap-bytes swap w! ;
: net-l@ ( address -- n ) dup net-w@ 16 lshift swap 2 + net-w@ or ;
: net-l! ( n address -- ) over 16 rshift over net-w!  2 + net-w! ;

6 constant mac-bytes
: move-mac ( from to -- ) mac-bytes move ;
create all-macs $ff c, $ff c, $ff c, $ff c, $ff c, $ff c, align        \ everybody

 6 offset: frame-from
12 offset: frame-kind   $0800 constant kind-ip   $0806 constant kind-arp
14 constant frame-header

: start-frame ( mac kind -- )
  new-frame  frame frame-kind net-w!  frame move-mac  our-mac frame frame-from move-mac ;

\ Runs a word, which returns a flag, until that is true or the time is over. It may use what
\ is below on the stack. Others can run meanwhile, so this is not for words with ALONE.
: wait-until ( xt ms -- flag )
  uptime + >r >r                         \ return stack: end xt
  begin r@ execute dup 0= while
    drop  r> r@ uptime < swap >r if r> r> 2drop false exit then
    wait-turn
  repeat r> r> 2drop ;

\ Our place in the network. Addresses are numbers: 10.0.2.15 is $0a00020f.
0 value our-address                      \ 0 if we have none
0 value our-mask                         \ the bits that are the same in all of our network
0 value gateway                          \ who passes on what is for other networks, or 0
0 value name-server
$ffffffff constant all-addresses

\ ---- The cards we know. They are asked again after a while, because they can change.

16 constant max-neighbours
24 constant neighbour-size
60000 constant neighbour-ms
create neighbours max-neighbours neighbour-size * allot
neighbours max-neighbours neighbour-size * erase
0 value next-neighbour                   \ the one that a new one replaces
 0 offset: neighbour-address
 8 offset: neighbour-mac
16 offset: neighbour-time

: neighbour ( n -- entry ) neighbour-size * neighbours + ;
: find-neighbour ( address -- entry | 0 )
  max-neighbours 0 do
    dup i neighbour neighbour-address @ = if drop i neighbour unloop exit then
  loop drop 0 ;
: known? ( address -- address flag )
  dup find-neighbour dup if neighbour-time @ uptime neighbour-ms - > then ;
: new-neighbour ( -- entry )
  next-neighbour neighbour  next-neighbour 1+ max-neighbours mod to next-neighbour ;
: learn ( mac address -- )
  alone dup find-neighbour ?dup 0= if new-neighbour then     \ mac address entry
  tuck neighbour-address !  uptime over neighbour-time !  neighbour-mac move-mac ;

\ ---- ARP: "who has this address?" goes to everybody, and that one answers.

$0001080006040001 constant arp-question  \ the start of it: Ethernet, IP, sizes, question
 6 offset: arp-kind
 8 offset: arp-from-mac
14 offset: arp-from
18 offset: arp-to-mac
24 offset: arp-to
28 constant arp-bytes

: send-arp ( address mac kind -- )
  alone over kind-arp start-frame
  frame frame-header +                   \ address mac kind message
  arp-question 32 rshift over net-l!  arp-question over 4 + net-l!
  tuck arp-kind net-w!  tuck arp-to-mac move-mac  tuck arp-to net-l!
  our-mac over arp-from-mac move-mac  our-address swap arp-from net-l!
  frame-header arp-bytes + send-frame ;
: ask-for ( address -- ) all-macs 1 send-arp ;

: about-ip? ( message -- flag ) dup net-l@ $00010800 =  swap 4 + net-w@ $0604 = and ;
: handle-arp ( message length -- )
  arp-bytes < if drop exit then
  dup about-ip? 0= if drop exit then
  dup arp-from net-l@ 0= if drop exit then             \ it only wants to know if we exist
  dup arp-to net-l@ our-address =  our-address 0<> and
  \ Others that ask for each other would fill our table.
  dup 2 pick arp-from net-l@ find-neighbour 0<> or if
    over arp-from-mac 2 pick arp-from net-l@ learn
  then                                   \ message for-us?
  over arp-kind net-w@ 1 = and if
    dup arp-from net-l@ swap arp-from-mac 2 send-arp
  else drop then ;

\ Which card gets what we send to an address. This can wait, for an answer and for room.
: next-stop ( address -- address )
  dup our-address = abort" that is the address of this computer"
  dup our-address xor our-mask and 0= if exit then
  drop gateway dup 0= abort" there is no way to that address" ;
: mac-for ( address -- mac )
  ['] room? 2000 wait-until 0= abort" the network card does not send"
  dup all-addresses = if drop all-macs exit then
  next-stop
  3 0 do
    known? if find-neighbour neighbour-mac unloop exit then
    dup ask-for  ['] known? 1000 wait-until drop
  loop
  known? 0= abort" nobody answers at that address"
  find-neighbour neighbour-mac ;
