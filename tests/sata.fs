\ The driver for SATA disks in user mode: who may ask it for what, what happens when it ends at any moment, and a
\ controller that is told to use forbidden memory. All disks of the tests are SATA disks, except for the one of nvme.fs.
new
\ The tests run words of the driver in the kernel, which usually does not have them.
include libraries/disk-driver/disk-driver.fs
include drivers/sata/sata.fs
default-words
look-inside system-words internals driver-words internals file-words internals disk-driver-words internals sata-words internals
driver sata constant sata-driver
sata-driver server-main @ constant right-main
create sector 512 allot
: in-user ( i*x in out xt -- j*x ) process >r r@ ['] in-process catch  r> end-process throw ;
: reads? { name length text size | found bytes -- flag }
  name length read-file to bytes to found  found bytes text size text=  found bytes free-file ;
: driver-runs? ( -- flag ) sata-driver server-process @ alive? ;

\ The driver has the controller, and the kernel asks it, too.
$010601 find-device constant sata-device
T{ driver-runs? sata-driver server-process @ device-of used-device @ sata-device = -> true true }T
T{ sector 512 0 0 drive-read sector 510 + w@ -> $aa55 }T
sector 512 0 drive-size 0 drive-read
\ expect: error: cannot read from that disk
sector 512 0 0 drive-write
\ expect: error: cannot write to that disk

\ If it has ended, it is started again. The server for files does not notice.
s" one" s" here" write-file
T{ sata-driver stop-server driver-runs? s" here" s" one" reads? driver-runs? -> false true true }T
T{ sata-driver stop-server sector 512 0 0 drive-read sector 510 + w@ -> $aa55 }T
sata-driver stop-server  s" two" s" here" write-file
T{ s" here" s" two" reads? -> true }T

\ The kernel checks each command. The answers are codes.
: ask-raw ( command sector count disk address -- status ) 5 here 0 0 sata-driver ask-with nip nip ;
T{ disk-read 0 1 0 sector ask-raw -> unshared-code }T
T{ disk-read 0 1 drives sector ask-raw 99 0 1 0 sector ask-raw -> failed-code failed-code }T
T{ disk-read 0 129 0 sector ask-raw disk-read -1 1 0 sector ask-raw -> failed-code failed-code }T
0 value room
buffer-bytes 4096 / sata-driver share-pages to room
T{ disk-read 0 1 0 room ask-raw room 510 + w@ -> 0 $aa55 }T
T{ disk-read 0 1 0 room 4096 + ask-raw -> unshared-code }T
room unshare-memory
: ask-there ( -- status ) 16 sata-driver share-pages >r disk-read 0 1 0 r> ask-raw ;
0 1 ' ask-there in-user
\ expect: error: this process is not a server
: other-reply ( text length code -- text length n ) drop ask-there ;
: run-other ['] other-reply serve-messages ;
server: other run-other
here 0 0 other ask-server
\ expect: error: this server may not use the disks
other stop-server
\ Not even the server for files can write to a disk that nobody has allowed.
: raw-write ( -- status ) disk-write 0 1 0 sata-driver served-buffer @ ask-raw ;
: tested-reply { text length code -- text length n }
  code 1000 = if text length begin-request disks-changed? drop sector 512 0 0 drive-read raw-write here 0 rot exit then
  text length code file-reply ;
: run-tested ['] tested-reply serve-files ;
file-server stop-server  ' run-tested file-server server-main !
T{ here 0 1000 file-server ask-server nip nip -> failed-code }T
file-server stop-server  ' run-file-server file-server server-main !
T{ s" here" s" two" reads? -> true }T

\ The driver ends at many moments while a file is written. The server for files repeats the command with a new driver,
\ so nothing is lost. CUTTER ends it after a number of cycles.
100000 constant cut-size
cut-size file-memory constant cut-text
: write-cut ( char -- ) cut-text cut-size rot fill  cut-text cut-size s" cut" write-file ;
: cut-char { | text length char -- char } \ or -1 if the file is a mixture
  s" cut" read-file to length to text  text c@ to char
  length cut-size =  text length char count-char length = and  text length free-file  if char else -1 then ;
0 value cut-time  0 value cut-old  0 value cut-new  0 value cut-wrong
: cutter ( -- ) alone cycles cut-time + begin schedule-servers drop dup cycles < until drop sata-driver stop-server ;
: wait-settled { message -- } begin message settled? 0= while help-servers repeat ;
: cut-once { char limit | shared message before after -- }
  cut-char to before
  cut-size file-pages file-server share-pages to shared  shared cut-size char fill
  any-file 0 $21 cut-size shared 5 s" cut" files-write file-server post-with to message
  limit to cut-time cutter  message wait-settled message forget-message
  shared unshare-memory  cut-char to after
  after char = if 1 +to cut-new else after before = if 1 +to cut-old else 1 +to cut-wrong then then ;
: cut-all { | whole -- }
  0 write-cut cycles 1 write-cut cycles swap - to whole
  42 2 do i  whole i i * * 800 / cut-once loop ;
cut-all
\ allow: error: the server has ended
T{ cut-wrong cut-old cut-new -> 0 0 40 }T
T{ s" last" s" here" write-file s" here" s" last" reads? -> true }T
delete cut
delete here
cut-text cut-size free-file

\ A driver that gives the controller an address in the kernel. Without an IOMMU, that would work, so it is not tried.
create victim 4096 allot  victim 4096 char v fill
: still-right? ( -- flag ) victim 4096 [char] v count-char 4096 = ;
: run-wild-sata ( command sector count place -- ok? ) victim to drive-buffer run-sata ;
: run-wild ( -- ) begin-sata ['] run-wild-sata to disk-runner  ['] disk-reply serve-messages ;
0 value faults
: count-fault ( address device access -- ) drop nip sata-device = if 1 +to faults then ;
: look-for-faults ( -- n ) 0 to faults  unit-count 0 ?do i nth-unit ['] count-fault each-fault loop  faults ;
: go-wild ( -- seen? )
  unit-count 0= if true exit then
  look-for-faults drop  sata-driver stop-server  ['] run-wild sata-driver server-main !
  sector 512 0 0 ['] drive-read catch if 2drop 2drop then
  sata-driver stop-server  right-main sata-driver server-main !  look-for-faults 0> ;
T{ go-wild still-right? -> true true }T
T{ sector 512 0 0 drive-read sector 510 + w@ look-for-faults -> $aa55 0 }T

\ What the driver tells about its disks. The ones that the kernel knows already are not added again.
0 value known  drives to known
T{ find-disks drives known = -> true }T
T{ 0 1 here 0 disk-list sata-driver ask-with rot drop swap found-bytes mod -> 0 0 }T
\ The kernel does not believe all of it. A partition has to be on its disk, and a disk needs a number and a size.
found-bytes buffer: told
: tell { place sectors marks first length -- added }
  place told found-place !  sectors told found-sectors !  marks told found-marks !  first told found-first !  length told found-length !
  drives  told 0 disk-driver add-disk  drives swap - ;
: forget-told ( -- ) known to drives ;
T{ 0 100 0 0 0 tell 77 0 0 0 0 tell 77 -1 0 0 0 tell -> 0 0 0 }T
T{ 77 100 0 0 0 tell drives 1- drive-writable? 77 100 0 0 0 tell forget-told -> 1 false 0 }T
T{ 77 100 shared-mark 0 0 tell drives 1- drive-writable? forget-told -> 1 true }T
data-drive constant old-data
: tell-part ( first length -- data-drive-set? ) { first length } -1 to data-drive
  77 1000 0 first length ['] tell catch if 2drop 2drop drop else drop then  data-drive 0< 0=  old-data to data-drive ;
T{ 100 900 tell-part drives known - forget-told -> true 2 }T
T{ 100 901 tell-part forget-told 33 10 tell-part forget-told 1000 1 tell-part forget-told 100 0 tell-part forget-told -> false false false false }T
\ allow: error: that partition cannot be used
\ A removed disk keeps its number for the time when it comes back, also at another port, which the lower half of its place stands for.
: lose ( place -- ) 0 disk-driver known-disk true swap drive drive-gone ! ;
T{ $500000001 100 data-mark 0 0 tell $500000001 lose known drive-size known drive-writable? -> 1 0 false }T
T{ $600000001 50 0 0 0 tell known drive-size $500000002 100 0 0 0 tell known drive-size known drive-writable? forget-told -> 1 0 0 100 false }T
\ Another disk with a data partition takes the place of a data disk that was removed, and keeps it.
: change-data ( -- same? same? )
  -1 to data-drive  $700000001 1000 0 100 500 tell drop data-drive  $700000001 lose
  $800000001 1000 data-mark 0 0 tell drop data-drive  $700000002 1000 0 100 500 tell drop data-drive
  old-data to data-drive  over = -rot <> ;
T{ change-data forget-told -> true true }T

\ If a driver does not work, its disks are gone until it does.
: fails true abort" this driver does not work" ;
file-server stop-server  sata-driver stop-server  ' fails sata-driver server-main !
: can-read? ( -- flag ) sector 512 0 0 ['] drive-read catch if 2drop 2drop false else true then ;
T{ can-read? -> false }T
T{ cr 0 disk-driver try-disks-of -> }T
\ allow: error: the server has ended
\ allow: error: this driver does not work
\ expect: The driver sata does not work.
right-main sata-driver server-main !
T{ can-read? sector 510 + w@ -> true $aa55 }T
default-words
forget sata-words
forget disk-driver-words
