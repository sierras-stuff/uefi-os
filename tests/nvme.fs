\ The server for NVMe disks. What it has in common with the one for SATA disks is tested there. One disk of the tests is
\ connected like this. It is not used for files, and its first sector begins with a mark.
new
look-inside system-words internals driver-words internals file-words internals
: first-nvme ( -- n | -1 ) -1 drives 0 ?do i drive drive-runner @ ['] run-nvme = if drop i leave then loop ;
first-nvme constant disk
create sector 512 allot
: driver-runs? ( -- flag ) nvme-driver server-process @ alive? ;
: marked? ( -- flag ) sector 512 erase  sector 512 0 disk drive-read  sector 12 s" an NVMe disk" text= ;

\ The driver has the controller, and runs again when somebody needs it.
T{ disk server-of nvme-driver = driver-runs? marked? -> true true true }T
T{ nvme-driver server-process @ device-of used-device @ 0 nvme-controller nvme-device @ = -> true }T
T{ nvme-driver stop-server driver-runs? marked? driver-runs? -> false true true }T
\ Nobody has allowed writing to the disk.
sector 512 0 disk drive-write
\ expect: error: cannot write to that disk

\ A driver cannot be asked for the disks of another one.
0 value room
16 nvme-driver share-pages to room
: ask-raw ( command sector count disk address server -- status ) >r 5 here 0 0 r> ask-with nip nip ;
T{ disk-read 0 1 0 room nvme-driver ask-raw -> failed-code }T
T{ disk-read 0 1 disk room nvme-driver ask-raw room 12 s" an NVMe disk" text= -> 0 true }T
room unshare-memory
16 sata-driver share-pages to room
T{ disk-read 0 1 disk room sata-driver ask-raw -> failed-code }T
room unshare-memory

\ What is written comes back: one page, two pages, and so many that the controller needs a list of them.
disk allow-drive
300000 constant much
much file-memory constant written  much file-memory constant read-again
: fill-text ( n -- ) much 0 do i over * i 9 rshift xor written i + c! loop drop ;
7 fill-text
: same-after? ( bytes -- flag )
  { bytes } written bytes 1 disk drive-write disk drive-flush
  read-again much erase  read-again bytes 1 disk drive-read  written bytes read-again bytes text= ;
T{ 512 same-after? 4096 same-after? 4608 same-after? 8192 same-after? 65536 same-after? much same-after? -> true true true true true true }T
\ A place after the end of the disk. The kernel refuses it, and so does the disk.
T{ disk-read 99999999 1 disk run-command -> false }T
disk drive drive-sectors @ constant true-size  99999999999 disk drive drive-sectors !
T{ disk-read 99999999 1 disk run-command -> false }T
true-size disk drive drive-sectors !
T{ marked? -> true }T

\ The driver ends at many moments, while it starts or during a command. The next one works with a new driver.
: wait-settled { message -- } begin message settled? 0= while help-servers repeat ;
: cutter ( time -- ) alone cycles + begin schedule-servers drop dup cycles < until drop nvme-driver stop-server ;
: cut-once { limit | shared message -- flag }
  nvme-driver stop-server  16 nvme-driver share-pages to shared
  disk-read 0 1 disk shared 5 here 0 0 nvme-driver post-with to message
  limit cutter  message wait-settled message forget-message  shared unshare-memory
  marked? ;
: full-time ( -- cycles ) nvme-driver stop-server cycles marked? drop cycles swap - ;
: cut-all { | whole good -- n } full-time to whole  40 0 do whole i * 30 / cut-once if 1 +to good then loop good ;
T{ cut-all -> 40 }T
\ allow: error: the server has ended

\ Before the power goes off, the disk rests. If the power stays on, it starts again, also if the driver has ended.
: rest ( -- at-rest? ) undisturbed rest-nvme nvme-resting nvme-at-rest 0 nvme-controller nvme-wait ;
T{ rest marked? -> true true }T
T{ nvme-driver stop-server rest marked? -> true true }T
\ It also works after the controller has been turned off. The command that notices this fails.
: turn-off ( -- ) 1 0 nvme-controller nvme-registers @ nvme-control bits-off ;
turn-off sector 512 0 disk drive-read
\ expect: error: cannot read from that disk
T{ marked? -> true }T

\ A driver that gives the controller an address in the kernel. Without an IOMMU, that would work, so it is not tried.
create victim 8192 allot  victim 4095 + -4096 and constant page  page 4096 char v fill
: still-right? ( -- flag ) 0 4096 0 do page i + c@ [char] v = if 1+ then loop 4096 = ;
: wild-reply ( text length code -- text length status )
  drop begin-request  0 number 1 number 2 number 3 number 4 number begin-command { sector n status }
  status if status no-text exit then
  page to drive-buffer  0 number sector 2 number n run-nvme end-command if 0 else failed-code then no-text ;
: run-wild { | controller -- }
  own-controller to controller  controller stop-nvme  start-access
  nvme-pages device-pages controller nvme-memory !  controller start-nvme
  ['] wild-reply serve-messages ;
0 value faults
: count-fault ( address device access -- ) drop nip 0 nvme-controller nvme-device @ = if 1 +to faults then ;
: look-for-faults ( -- n ) 0 to faults  unit-count 0 ?do i nth-unit ['] count-fault each-fault loop  faults ;
: with-driver ( xt -- ) nvme-driver stop-server nvme-driver server-main ! ;
: go-wild ( -- seen? )
  unit-count 0= if true exit then
  look-for-faults drop  ['] run-wild with-driver
  disk-read 0 1 disk run-command drop
  ['] run-nvme-driver with-driver  look-for-faults 0> ;
T{ go-wild still-right? marked? look-for-faults -> true true true 0 }T

\ If the driver does not work, the kernel keeps the disk. Later it can be tried again.
file-server stop-server
: fails true abort" this driver does not work" ;
' fails with-driver cr 0 serve-nvme
\ allow: error: this driver does not work
\ expect: The driver for NVMe disks stays in the kernel.
T{ disk server-of marked? driver-runs? 65536 same-after? -> 0 true false true }T
' run-nvme-driver with-driver
T{ 0 serve-nvme driver-runs? marked? 65536 same-after? -> true true true }T
false disk drive drive-allowed !
written much free-file  read-again much free-file
default-words
