\ The driver of the network card, a server of its own. The card is the virtual one of QEMU and others, called virtio, which
\ is much simpler than real ones: it reads the places of the frames from memory.
\
\ The server for the protocols (server.fs) is its only client. Both share the board (common/net/frames.fs), so frames need no
\ messages. The card writes to memory on its own, and the IOMMU keeps it to the board and the queues, if there is one.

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
  device item 8 + pci@ + ;             \ where in the area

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

\ ---- Queues, one for each direction. A queue has a table of frames, a ring in which the driver gives
\ frames to the card, and a ring in which the card returns them. The counts of these go up forever, in 16
\ bits. Only the driver and the card can reach a queue.

32 constant queue-length
   0 offset: frame-table                 \ a slot for each
1024 offset: given                       \ flags, count, numbers of frames
2048 offset: returned                    \ flags, count; for each: number and length

structure
  cell: slot-address
  l: slot-length
  w: slot-flags
  2 +                                    \ for frames in several pieces, which are not used
end-structure slot-bytes
: slot-of ( n queue -- slot ) frame-table swap slot-bytes * + ;
: count- ( a b -- n ) - $ffff and ;
: returned-count ( queue -- n ) returned 2 + w@ ;
: returned-frame ( n queue -- address ) returned 4 + swap queue-length mod 8 * + ;
: give { n queue | count -- }
  queue given 2 + w@ to count
  n  queue given 4 + count queue-length mod 2* +  w!
  count 1+ queue given 2 + w! ;          \ the card may use it from here on

: fill-table { rooms flags queue | slot -- } \ rooms: the memory of the frames
  queue-length 0 do
    i queue slot-of to slot
    rooms i frame-room * + slot slot-address !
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

0 value receive-queue  0 value send-queue
0 value receive-bell   0 value send-bell           \ writing there wakes the card

\ ---- Starting the card

0 value board                            \ the memory that both servers use, or 0
0 value board-owner                      \ the number of the process that has asked for it
0 value arrived  0 value read            \ frames that the card has filled, and that the client is done with
0 value written  0 value gone            \ frames that the client wants to send, and that the card has sent

: add-status ( n -- ) card-status c@ or card-status c! ;
\ Only the features that are needed: 5 has the address, and 32 is this design. With 33, the card respects the IOMMU.
: choose-features ( -- )
  0 offered-choice l!  offered-features l@ $20 and  0 wanted-choice l!  wanted-features l!
  1 offered-choice l!  offered-features l@ 3 and    1 wanted-choice l!  wanted-features l!
  8 add-status
  card-status c@ 8 and 0= abort" this network card needs a newer driver" ;
: read-mac ( device -- )
  4 map-group dup 0= abort" the network card has no address"
  6 0 do dup i + c@ board board-mac i + c! loop drop ;

\ Resetting the card also ends its access to memory, which can be freed then.
: reset-card ( -- )
  0 card-status c!
  uptime begin card-status c@ while
    dup too-late? abort" the network card does not start"
  repeat drop ;
: find-registers ( -- device )
  own-device dup 0< abort" there is no network card"
  dup 1 map-group dup 0= abort" this network card needs an older driver" to card-registers ;
: need-queues ( -- )
  receive-queue if exit then
  2 device-pages dup to receive-queue 4096 + to send-queue ;
: start-card { device | bells bell-distance -- }
  need-queues  receive-queue 8192 erase
  1 add-status  2 add-status  choose-features  device read-mac
  board receive-rooms 2 receive-queue fill-table           \ the card writes to these
  board send-rooms    0 send-queue    fill-table
  device 2 map-group to bells  device device 2 find-group 16 + pci@ to bell-distance
  receive-queue 0 bells bell-distance start-queue to receive-bell
  send-queue 1 bells bell-distance start-queue to send-bell
  0 to arrived  0 to read  0 to written  0 to gone
  4 add-status
  queue-length 0 do i receive-queue give loop  0 receive-bell w! ;

\ ---- Exchanging frames

: frame-waiting? ( -- flag ) receive-queue returned-count arrived $ffff and <> ;
\ Notes on the board what the card has done.
: look-at-card ( -- )
  begin frame-waiting? while
    arrived receive-queue returned-frame
    dup l@ queue-length mod  arrived board arrival !
    4 + l@ frame-room min before-frame - 0 max  arrived board arrival cell+ !
    1 +to arrived
  repeat
  written  written send-queue returned-count count-  - to gone
  arrived board board-arrived !  gone board board-gone ! ;

: take-back ( new-read -- ) \ gives the card the room of what was read
  dup read = if drop exit then
  begin read over < while
    read receive-queue returned-frame l@ queue-length mod receive-queue give  1 +to read
  repeat drop  0 receive-bell w! ;
: send-written ( new-written -- )
  dup written = if drop exit then
  begin written over < while
    written board send-length @ 0 max frame-room before-frame - min  before-frame +
    written queue-length mod send-queue slot-of slot-length l!
    written queue-length mod send-queue give  1 +to written
  repeat drop  1 send-bell w! ;
: check-counts { new-written new-read -- }
  new-read read - 0 arrived read - 1+ within 0=
  new-written gone - 0 queue-length 1+ within 0= or  new-written written < or
  abort" the server for the network has lost count" ;
: exchange ( -- )
  look-at-card
  board board-written @  board board-read @  2dup check-counts  take-back  send-written ;

\ The card makes no interrupts. WAIT-CHANGES looks at the rings instead, at least every millisecond. What the card has sent
\ only matters once the client has no room left.
create watched 4 16 * allot
: watch ( address n -- ) 16 * watched + 2dup ! nip dup @ l@ swap cell+ ! ;
: begin-watching ( -- ) \ before looking, so that no change is missed
  receive-queue returned 0 watch  board board-written 1 watch  board board-read 2 watch  send-queue returned 3 watch ;
: watched-bytes ( -- n ) written gone - queue-length = if 4 else 3 then 16 * ;

\ ---- Requests. There is only one: for the board. Its address is the answer. If the client has ended, the next one gets
\ a new board.

: check-client ( -- )
  board if board-owner sender-exists?  board-owner message-sender <> and abort" the network card is in use" then ;
: open-card { | device new -- }
  find-registers to device  check-client  board-pages device-pages-for-sender to new
  reset-card  board if board unshare-memory then
  new to board  message-sender to board-owner
  start-access  device start-card ;
: card-reply ( text length code -- text length code ) drop open-card board ;

$7fffffffffffffff constant whenever
: run-card ( -- )
  begin
    board if begin-watching exchange  watched watched-bytes whenever wait-changes else true then
    if ['] card-reply serve-message then
  again ;

server: card-driver run-card
  find-card uses-pci
