\ The network card. This is the virtual one of QEMU and others, called virtio, which is much simpler
\ than real ones: it reads the places of the frames from shared memory.
\
\ Nothing is sent before a word needs the network (see network.fs).

default-words system-words internals
part net-words

\ ---- Finding its registers. There are several groups. For each, the settings of the device
\ have an item that says in which area the group is, and where. The items form a list.

: virtio-card? ( device -- flag ) 0 pci@ dup $10001af4 = swap $10411af4 = or ;
: find-card ( -- device | -1 )
  -1 begin next-device dup 0< 0= while dup virtio-card? if exit then repeat ;
: find-group { device kind | item -- offset | 0 }
  device 52 pci@ $fc and to item
  begin item while
    device item pci@  dup $ff and 9 =  swap 24 rshift kind =  and if item exit then
    device item pci@ 8 rshift $fc and to item
  repeat 0 ;
: map-group { device kind | item -- address | 0 }
  device kind find-group to item
  item 0= if 0 exit then
  device  device item 4 + pci@ $ff and  device-area ?dup 0= if 0 exit then
  device item 8 + pci@ +  device item 12 + pci@  map-device ;   \ where in the area, and size

0 value card-registers
: register: ( n "name" -- ) ['] card-registers >body part-of: ;
 0 register: offered-choice              \ which 32 of the features are in the next one
 4 register: offered-features
 8 register: wanted-choice
12 register: wanted-features
20 register: card-status
22 register: queue-choice                \ which queue the ones below are about
24 register: queue-size
28 register: queue-enabled
30 register: queue-bell
32 register: queue-frames
40 register: queue-given
48 register: queue-returned

\ ---- Queues, one for each direction. The memory of a queue has a table of frames, a ring in
\ which the driver gives frames to the card, and a ring in which it returns them. The counts of
\ these go up forever, in 16 bits.

32 constant queue-length
2048 constant frame-room                 \ memory for one frame, and for what is before it
12 constant before-frame                 \ bytes about features that are not used
1518 constant max-frame
   0 offset: frame-table                 \ a slot for each
1024 offset: given                       \ flags, count, numbers of frames
2048 offset: returned                    \ flags, count; for each: number and length

0 value receive-queue  0 value send-queue
0 value receive-bell   0 value send-bell           \ writing there wakes the card
0 value received  0 value sent           \ how many have been dealt with

structure
  cell: slot-address
  l: slot-length
  w: slot-flags
  2 +                                    \ for frames in several pieces, which are not used
end-structure slot-bytes
: slot-of ( n queue -- slot ) frame-table swap slot-bytes * + ;

: frame-memory ( n queue -- address ) 4096 + swap frame-room * + ;
: given-count    ( queue -- n ) given 2 + w@ ;
: returned-count ( queue -- n ) returned 2 + w@ ;
: count- ( a b -- n ) - $ffff and ;
: give { n queue | count -- }
  queue given-count to count
  n  queue given 4 + count queue-length mod 2* +  w!
  count 1+ queue given 2 + w! ;          \ the card may use it from here on

: fill-table { flags queue | slot -- }
  queue-length 0 do
    i queue slot-of to slot
    i queue frame-memory slot slot-address !
    frame-room slot slot-length l!  flags slot slot-flags w!
  loop ;
: start-queue { queue n bells bell-distance -- bell }
  n queue-choice w!
  queue-size w@ queue-length < abort" the network card has too little room"
  queue-length queue-size w!
  queue frame-table queue-frames address!
  queue given queue-given address!  1 queue given w!       \ no interrupts
  queue returned queue-returned address!
  queue-bell w@ bell-distance * bells +  1 queue-enabled w! ;

\ ---- Starting the card

create our-mac 8 allot
false value card-works
: queue-pages ( -- n ) queue-length frame-room * 4096 / 1+ ;
: new-queue ( old -- queue )
  ?dup 0= if queue-pages pages dup 0= abort" there is no memory for the network" then
  dup queue-pages 4096 * erase ;
: add-status ( n -- ) card-status c@ or card-status c! ;
: choose-features ( -- ) \ only those that are needed: 5 has the address, and 32 is this design
  0 offered-choice l!  offered-features l@ $20 and  0 wanted-choice l!  wanted-features l!
  1 offered-choice l!  offered-features l@ 1 and    1 wanted-choice l!  wanted-features l!
  8 add-status
  card-status c@ 8 and 0= abort" this network card needs a newer driver" ;
: read-mac ( device -- )
  4 map-group dup 0= abort" the network card has no address"
  6 0 do dup i + c@ our-mac i + c! loop drop ;

: start-card ( -- )
  undisturbed card-works if exit then
  find-card { device | bells bell-distance }
  device 0< abort" there is no network card"
  device enable-device
  device 1 map-group dup 0= abort" this network card needs an older driver" to card-registers
  0 card-status c!                       \ forgets what the firmware did
  uptime begin card-status c@ while
    dup too-late? abort" the network card does not start"
  repeat drop
  1 add-status  2 add-status  choose-features  device read-mac
  receive-queue new-queue to receive-queue  send-queue new-queue to send-queue
  0 to received  0 to sent
  2 receive-queue fill-table             \ the card writes to these
  0 send-queue fill-table
  device 2 map-group to bells  device device 2 find-group 16 + pci@ to bell-distance
  receive-queue 0 bells bell-distance start-queue to receive-bell
  send-queue 1 bells bell-distance start-queue to send-bell
  4 add-status
  queue-length 0 do i receive-queue give loop  0 receive-bell w!
  true to card-works ;

\ ---- Frames. All of these are for words that begin with ALONE.

\ What has arrived. Only one task may read it, and says when it is done with a frame.
: frame-waiting? ( -- flag ) receive-queue returned-count received <> ;
: next-returned ( -- address ) received queue-length mod 8 * receive-queue returned 4 + + ;
: next-frame ( -- frame length )
  next-returned dup l@ queue-length mod receive-queue frame-memory before-frame +
  swap 4 + l@ frame-room min before-frame - 0 max ;
: frame-done ( -- )
  next-returned l@ queue-length mod receive-queue give  0 receive-bell w!
  received 1+ $ffff and to received ;

\ A frame is put together at FRAME, and then sent. If the card still has all that it was given,
\ the frame is lost, as can happen anywhere in a network. Words that can wait for room do so before,
\ without ALONE, because what arrives has to be read meanwhile.
0 value frame
create lost-frame frame-room allot
: room? ( -- flag ) sent send-queue returned-count count- queue-length < ;
: new-frame ( -- )
  room? if sent queue-length mod send-queue frame-memory else lost-frame then
  before-frame + to frame ;
: send-frame ( length -- )
  undisturbed { length | n }
  frame before-frame - lost-frame = if exit then
  length 60 < if frame length + 60 length - erase  60 to length then     \ no frame is shorter
  sent queue-length mod to n
  length before-frame + n send-queue slot-of slot-length l!
  n send-queue give  sent 1+ $ffff and to sent  1 send-bell w! ;
