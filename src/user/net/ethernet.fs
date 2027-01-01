\ Ethernet frames, and ARP, which finds the card that belongs to an address.
\
\ A frame begins with the numbers of two cards (their MAC addresses, 6 bytes), to and from,
\ and what is in it.

create all-macs $ff c, $ff c, $ff c, $ff c, $ff c, $ff c, align        \ everybody

structure
  mac-bytes bytes: frame-to
  mac-bytes bytes: frame-from
  w: frame-kind
end-structure frame-header
$0800 constant kind-ip   $0806 constant kind-arp

: start-frame ( mac kind -- )
  new-frame frame put-at  swap put-mac  our-mac put-mac  put-w ;
: send-put ( -- ) frame put-length send-frame ;            \ all that was put since then

\ The place of the OS in the network. Addresses are numbers: 10.0.2.15 is $0a00020f.
0 value our-address                      \ 0 if there is none
0 value our-mask                         \ the bits that are the same in the whole network
0 value gateway                          \ who passes on what is for other networks, or 0
0 value name-server
$ffffffff constant all-addresses

\ ---- The cards that are known. They are asked again after a while, because they can change.

60000 constant neighbour-ms
structure
  cell: neighbour-address
  8 bytes: neighbour-mac
  cell: neighbour-time                   \ when it was learned, or 0
  cell: neighbour-asked                  \ how often it was asked since then, and when
  cell: neighbour-asked-at
end-structure neighbour-size
16 neighbour-size table: neighbour

: find-neighbour { address -- entry | 0 }
  ['] neighbour room-of 0 do
    i neighbour neighbour-address @ address = if i neighbour exit then
  loop 0 ;
: known? ( entry -- flag ) neighbour-time @ dup if uptime neighbour-ms - > then ;
3 constant arp-tries  1000 constant arp-patience
: waited-for ( entry -- ms ) neighbour-asked-at @ uptime swap - ;
\ Its place can be used for another one if it has to be asked again, and nobody waits for its answer.
: outdated? ( entry -- flag )
  dup neighbour-address @ 0=  over known? 0= 2 pick waited-for 5 arp-patience * > and  or nip ;
: free-neighbour ( -- entry | 0 )
  ['] neighbour room-of 0 do i neighbour outdated? if i neighbour unloop exit then loop 0 ;
: new-neighbour { address entry -- entry } entry neighbour-size erase  address entry neighbour-address !  entry ;
: neighbour-for ( address -- entry ) \ also a new one
  dup find-neighbour ?dup if nip exit then
  free-neighbour ?dup 0= if ['] neighbour another-entry then new-neighbour ;
\ Others decide how many ask for the OS. So the table does not grow for them, and it can ask them later.
: learn { mac address | entry -- }
  address find-neighbour to entry
  entry 0= if free-neighbour ?dup 0= if exit then address swap new-neighbour to entry then
  uptime 1 max entry neighbour-time !  0 entry neighbour-asked !
  mac entry neighbour-mac move-mac ;

\ ---- ARP: "who has this address?" goes to all cards, and the one that has it answers.

structure
  w: arp-network
  w: arp-protocol                        \ whose addresses it is about
  w: arp-sizes                           \ of a MAC address and of the other kind
  w: arp-kind                            \ 1 for a question, 2 for an answer
  mac-bytes bytes: arp-from-mac
  l: arp-from
  mac-bytes bytes: arp-to-mac
  l: arp-to
end-structure arp-bytes

: send-arp ( address mac kind -- )
  { address mac kind }
  mac kind-arp start-frame
  1 put-w  kind-ip put-w  mac-bytes put-c  4 put-c         \ Ethernet, IP, and their sizes
  kind put-w
  our-mac put-mac  our-address put-l
  mac put-mac  address put-l  send-put ;
: ask-for ( address -- ) all-macs 1 send-arp ;

: about-ip? ( message -- flag )
  dup net-l@ $00010800 =  swap arp-sizes net-w@ $0604 = and ;
: handle-arp { message length | sender for-us? -- }
  length arp-bytes < if exit then
  message about-ip? 0= if exit then
  message arp-from net-l@ to sender
  sender 0= if exit then                 \ it only asks whether the OS exists
  message arp-to net-l@ our-address =  our-address 0<> and to for-us?
  \ Those that ask for each other do not matter.
  for-us?  sender find-neighbour or if message arp-from-mac sender learn then
  for-us?  message arp-kind net-w@ 1 = and if sender message arp-from-mac 2 send-arp then ;

\ Which card gets what is sent to an address. This can take several requests, for an answer and for room.
: next-stop ( address -- address )
  dup our-address = abort" that is the address of this computer"
  dup our-address xor our-mask and 0= if exit then
  drop gateway dup 0= abort" there is no way to that address" ;
: ask-neighbour { entry | waited -- }
  entry waited-for to waited
  waited 5 arp-patience * > if 0 entry neighbour-asked ! then      \ That was for somebody else.
  entry neighbour-asked @ 0<> waited arp-patience < and if exit then
  entry neighbour-asked @ arp-tries = if
    0 entry neighbour-asked !  true abort" nobody answers at that address" then
  entry neighbour-address @ ask-for
  1 entry neighbour-asked +!  uptime entry neighbour-asked-at ! ;
: mac-for ( address -- mac )
  room? 0= if later then
  dup all-addresses = if drop all-macs exit then
  next-stop neighbour-for
  dup known? if neighbour-mac else ask-neighbour later then ;
