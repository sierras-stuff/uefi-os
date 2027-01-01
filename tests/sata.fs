\ The driver for SATA disks in user mode: who may ask it for what, what happens when it ends at any moment, and a
\ controller that is told to use forbidden memory. All disks of the tests are SATA disks, except for the one of nvme.fs.
new
look-inside system-words internals driver-words internals file-words internals
create sector 512 allot
: in-user ( i*x in out xt -- j*x ) process >r r@ ['] in-process catch  r> end-process throw ;
: reads? { name length text size | found bytes -- flag }
  name length read-file to bytes to found  found bytes text size text=  found bytes free-file ;
: driver-runs? ( -- flag ) sata-driver server-process @ alive? ;

\ The driver has the controller, and the kernel uses it as well.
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
: direct-write ( -- status ) disk-write 0 1 0 drive-buffer drive-command ;
: tested-reply { text length code -- text length n }
  code 1000 = if text length begin-request disks-changed? drop sector 512 0 0 drive-read raw-write here 0 rot exit then
  code 1001 = if disks-changed? drop direct-write here 0 rot exit then
  text length code file-reply ;
: run-tested ['] tested-reply serve-files ;
file-server stop-server  ' run-tested file-server server-main !
T{ here 0 1000 file-server ask-server nip nip here 0 1001 file-server ask-server nip nip -> failed-code failed-code }T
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
: wild-reply ( text length code -- text length status )
  drop begin-request  0 number 1 number 2 number 3 number 4 number begin-command { sector n status }
  status if status no-text exit then
  victim to drive-buffer  0 number sector 2 number n run-sata end-command if 0 else failed-code then no-text ;
: run-wild ( -- )
  stop-ports drop start-access
  drives 0 ?do i sata-disk? if 1 device-pages i drive drive-memory ! i drive start-port then loop
  ['] wild-reply serve-messages ;
0 value faults
: count-fault ( address device access -- ) drop nip sata-device = if 1 +to faults then ;
: look-for-faults ( -- n ) 0 to faults  unit-count 0 ?do i nth-unit ['] count-fault each-fault loop  faults ;
: go-wild ( -- seen? )
  unit-count 0= if true exit then
  look-for-faults drop  sata-driver stop-server  ['] run-wild sata-driver server-main !
  sector 512 0 0 ['] drive-read catch if 2drop 2drop then
  sata-driver stop-server  ['] run-sata-driver sata-driver server-main !  look-for-faults 0> ;
T{ go-wild still-right? -> true true }T
T{ sector 512 0 0 drive-read sector 510 + w@ look-for-faults -> $aa55 0 }T

\ If the driver does not work, the kernel keeps the disks. Later it can be tried again.
file-server stop-server cr keep-sata
T{ driver-runs? sector 512 0 0 drive-read sector 510 + w@ -> false $aa55 }T
\ expect: The driver for SATA disks stays in the kernel.
T{ s" text" s" kept" write-file s" kept" s" text" reads? driver-runs? -> true false }T
T{ file-server stop-server serve-sata driver-runs? s" kept" s" text" reads? -> true true }T
delete kept
default-words
