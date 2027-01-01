\ PCI devices for drivers in user mode, and the IOMMU. The device here is the network card. The tests also pass
\ without an IOMMU, and then leave out what only that can do.
new
look-inside system-words internals driver-words internals net-words internals
network-server stop-server  card-driver stop-server
unit-count 0> constant protected?
find-card constant card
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
: wait-for-none 5 0 do here i 16 * + 8 0 fill loop here 80 0 wait-changes ;
: wait-for-foreign victim here ! 0 here 8 + ! here 16 0 wait-changes ;
\ The card gets a frame to send, and the place for its answer is in the kernel.
: begin-card find-registers reset-card board-pages device-pages to board start-access start-card ;
: send-one 100 0 board send-length ! 1 send-written 50 ms ;
: sends-own begin-card send-one look-at-card gone ;
: reads-victim begin-card victim 0 send-queue slot-of slot-address ! send-one look-at-card gone ;
create test-words ' own-card , ' own-vendor , ' other-setting , ' no-setting , ' far-setting , ' two-pages ,
' gives-back , ' wait-for-none , ' wait-for-foreign , ' sends-own , ' reads-victim ,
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

\ Waiting for a change only works with memory that is shared.
7 ask-driver
\ expect: error: a server can only wait for 4 changes
8 ask-driver
\ expect: error: that memory is not shared any more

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
: count-fault ( fault -- ) 8 + @ $ffff and card = if 1 +to faults then ;
: look-for-faults ( -- n ) 0 to faults  unit-count 0 ?do i nth-unit ['] count-fault each-fault loop  faults ;
T{ 9 ask-driver look-for-faults -> 1 0 }T
T{ test-driver stop-server 10 ask-driver drop look-for-faults 0> -> protected? }T
T{ look-for-faults still-right? -> 0 true }T
: disks-work? ( name length -- flag ) read-file { text length } text length s" text" text=  text length free-file ;
\ All others still work, among them the disks.
T{ s" text" s" shared:here" write-file s" shared:here" disks-work? s" shared:here" delete-file -> true }T
test-driver stop-server

: ask-card ( -- n ) here 0 0 card-driver ask-server nip nip ;
ask-card
\ expect: error: only a server can ask for that
card-driver stop-server

\ The command shows which devices have drivers.
cr iommu
: shown cr ." the protocols get a card of their own again" cr ;
T{ need-network shown -> }T
\ expect: the protocols get a card of their own again
T{ card-driver server-process @ device-of used-device @ -> card }T
\ After an error of the driver, both start again with the next request.
card-driver stop-server 50 ms
\ expect: error: that memory is not shared any more
T{ need-network card-driver server-process @ 0<> -> true }T
default-words
