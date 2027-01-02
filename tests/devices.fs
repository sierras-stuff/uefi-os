\ PCI devices for drivers in user mode, and the IOMMU. The device here is the network card. The tests also pass
\ without an IOMMU, and then leave out what only that can do.
new
include drivers/virtio-net/virtio-net.fs
default-words
look-inside system-words internals driver-words internals net-words internals virtio-net-words internals
network-server stop-server  card-driver stop-server
unit-count 0> constant protected?
card-driver server-pci @ constant card
: bus-master? ( -- flag ) card 4 pci@ 4 and 0<> ;

\ A driver for tests. It runs the word whose number is in the code, and that one returns a number.
create victim 4096 allot  victim 4096 char v fill
: still-right? ( -- flag ) true 4096 0 do victim i + c@ [char] v = and loop ;
0 value spare
: own-card own-device ;
: own-vendor own-device 0 pci@ $ffff and ;
: other-setting 0 0 pci@ ;
: no-setting own-device 2 pci@ ;
: far-setting own-device 256 pci@ ;
: two-pages 2 device-pages dup to spare  dup 8192 bounds do i c@ or loop 255 and 0= ;
: gives-back spare unshare-memory 0 ;
create many-items 300 16 * allot
: waits-for-many \ 300 numbers that do not change
  1 device-pages { page }  300 0 do  page i 4 * +  many-items i 16 * +  !  0 many-items i 16 * + 8 + !  loop
  uptime  many-items 4800 uptime 50 + wait-device  uptime swap - ;
: wait-for-foreign victim here ! 0 here 8 + ! here 16 0 wait-changes ;
\ The card gets a frame to send, and the place for its answer is in the kernel.
: begin-card find-registers reset-card board-pages device-pages to board start-access start-card ;
: send-one 100 0 board send-length ! 1 send-written 50 ms ;
: waits-for-time 1 device-pages here ! 0 here 8 + !  uptime  here 16 uptime 50 + wait-device  uptime swap - ;
: sends-own begin-card send-one look-at-card gone ;
: reads-victim begin-card victim 0 send-queue slot-of slot-address ! send-one look-at-card gone ;
create test-words ' own-card , ' own-vendor , ' other-setting , ' no-setting , ' far-setting , ' two-pages ,
' gives-back , ' waits-for-many , ' wait-for-foreign , ' sends-own , ' reads-victim , ' waits-for-time ,
: test-reply ( text length code -- text length n ) nip nip cells test-words + @ execute here 0 rot ;
: run-test-driver ['] test-reply serve-messages ;
server: test-driver run-test-driver
  card uses-pci
: ask-driver ( n -- n ) >r here 0 r> test-driver ask-server nip nip ;

\ A driver has only one device, and sees only the settings of that one.
T{ 0 ask-driver 1 ask-driver -> card $1af4 }T
2 ask-driver
\ expect: error: that is not the device of this driver
3 ask-driver
\ expect: error: a device has no such setting
4 ask-driver
\ expect: error: a device has no such setting
T{ own-device -> -1 }T

\ The device accesses no memory before the driver says so, and none after the driver has ended.
T{ bus-master? 9 ask-driver bus-master? -> false 1 true }T
T{ test-driver stop-server bus-master? -> false }T

\ A second driver cannot have the same device.
: run-rival ['] test-reply serve-messages ;
server: rival run-rival
  card uses-pci
T{ 0 ask-driver -> card }T
here 0 0 rival ask-server
\ expect: error: another driver has that device
T{ rival stop-server 0 ask-driver -> card }T

\ Memory for the device is filled with zeros. It comes back, and so do the tables of the IOMMU.
T{ 5 ask-driver 6 ask-driver -> true 0 }T
: used-by-driver ( -- n ) pages-free 9 ask-driver drop test-driver stop-server pages-free - ;
T{ test-driver stop-server used-by-driver used-by-driver 2drop used-by-driver -> 0 }T

\ A driver can wait for any number of changes, but only in memory that is shared.
T{ 7 ask-driver 50 80 within -> true }T
8 ask-driver
\ expect: error: that memory is not shared any more

\ WAIT-DEVICE ends at its time, although another message is waiting, which would end WAIT-CHANGES.
: ask-soon ( -- ) 10 ms 0 ask-driver drop ;
T{ ' ask-soon start-task drop  11 ask-driver 50 100 within -> true }T
20 ms

\ Only a driver can do any of this.
: in-user ( i*x in out xt -- j*x ) process >r r@ ['] in-process catch  r> end-process throw ;
device-pages
\ expect: error: only a driver has a device
start-access
\ expect: error: only a driver has a device
: asks-pages 1 device-pages drop ;
0 0 ' asks-pages in-user
\ expect: error: this process has no device
: asks-setting 0 0 pci@ drop ;
0 0 ' asks-setting in-user
\ expect: error: that is not the device of this driver
T{ 0 1 ' own-device in-user -> -1 }T

\ The card is told to send what is in the memory of the kernel. The IOMMU prevents that, and knows who tried.
0 value faults
: count-fault ( address device access -- ) drop nip card = if 1 +to faults then ;
: look-for-faults ( -- n ) 0 to faults  unit-count 0 ?do i nth-unit ['] count-fault each-fault loop  faults ;
T{ 9 ask-driver look-for-faults -> 1 0 }T
T{ test-driver stop-server 10 ask-driver drop look-for-faults 0> -> protected? }T
T{ look-for-faults still-right? -> 0 true }T
: disks-work? ( name length -- flag ) read-file { text length } text length s" text" text=  text length free-file ;
\ All others still work, among them the disks.
T{ s" text" s" shared:here" write-file s" shared:here" disks-work? s" shared:here" delete-file -> true }T
test-driver stop-server

\ The table of the firmware for AMD computers names the devices of a unit in several ways. This one has all of them.
create amd-block 128 allot  amd-block 128 erase  $11 amd-block c!
amd-block 40 + value block-end
: add-bytes ( x n -- ) 0 do dup block-end c! 8 rshift 1 +to block-end loop drop ;
$1002 4 add-bytes                             \ device $10
$1803 4 add-bytes  $1f04 4 add-bytes          \ $18 to $1f
0 4 add-bytes
$2043 4 add-bytes  $800 4 add-bytes  $2704 4 add-bytes  \ $20 to $27, seen as device 8
$3042 4 add-bytes  $3100 4 add-bytes          \ $30, seen as device $31
$f0 21 add-bytes  3 1 add-bytes  $020202 3 add-bytes    \ a name of 3 letters, for a device that is not on PCI
$4046 8 add-bytes                             \ $40
$4847 8 add-bytes  $4f04 4 add-bytes          \ $48 to $4f
block-end amd-block - amd-block 2 + w!
create amd-unit unit-size allot  amd-block amd-unit unit-entry !
: named ( device -- flag ) amd-unit amd-names? ;
T{ $10 named $18 named $1b named $1f named $40 named $48 named $4f named -> true true true true true true true }T
T{ 0 named $11 named $17 named $28 named $41 named $50 named -> false false false false false false }T
\ Devices that share a number cannot be restricted alone.
T{ $20 named $27 named $30 named $31 named -> false false false false }T

\ A unit that does not start is left out, and the system goes on.
: no-start ( unit -- ) drop true abort" the IOMMU does not answer" ;
create bad-kind  ' drop , ' 0<> , ' drop , ' no-start , ' drop ,
: try-start { | kind -- usable? starts? usable? } \ as both words use UNIT-KIND
  unit-kind to kind  bad-kind to unit-kind
  0 amd-unit unit-failed !  0 amd-unit unit-table !
  cr amd-unit usable-unit?  amd-unit unit-starts?  amd-unit usable-unit?  kind to unit-kind ;
T{ try-start -> true false false }T
\ expect: error: the IOMMU does not answer
\ expect: The IOMMU does not start, so it is not used.

\ What such a unit notes about a page that exists, about one that does not, and about a wrong command
create event 16 allot  $1234000 event cell+ !
: as-it-is ;
: seen-event ( x -- address device access ) event ! event ['] as-it-is amd-event ;
T{ $2030000000000010 seen-event -> $1234000 $10 fault-write }T
T{ $2010000000000010 seen-event -> $1234000 $10 fault-read }T
T{ $2020000000000010 seen-event -> $1234000 $10 fault-unknown }T
T{ $5000000000000000 seen-event -> }T

: ask-card ( -- n ) here 0 0 card-driver ask-server nip nip ;
ask-card
\ expect: error: only a server can ask for that
card-driver stop-server

\ The commands show which devices have drivers.
cr iommu
T{ drivers driver virtio-net card-driver = -> true }T
\ expect: Network
\ expect: Disks
T{ card-driver server-driver @ driver-category s" Network" text= -> true }T
driver none
\ expect: error: none is not a driver in use
: shown cr ." the protocols get a card of their own again" cr ;
T{ need-network shown -> }T
\ expect: the protocols get a card of their own again
T{ card-driver server-process @ device-of used-device @ -> card }T
\ After an error of the driver, both start again with the next request.
card-driver stop-server 50 ms
\ expect: error: that memory is not shared any more
T{ need-network card-driver server-process @ 0<> -> true }T
default-words
forget virtio-net-words
