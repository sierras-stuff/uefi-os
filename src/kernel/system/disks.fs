\ What the kernel does for disks: it checks who may use them for what, and adds those that the drivers have found.
\
\ The server that reads and writes files (user/files/server.fs) runs DRIVE-READ and the like itself, and only their commands
\ go to the drivers, which are servers, too. For each one, the kernel decides here whether the server may do that, as it has
\ the list of disks that can be written.
\
\ The server remembers a part of what it has read. When somebody else has written something, that may be
\ wrong, and what it reads next would not fit the rest. So it asks before each request, and if a disk is
\ written by others after that, its commands only cause the error CHANGED-CODE until it asks again.

1002 constant changed-code
1003 constant unshared-code              \ The driver does not have the buffer for the data.
-1 constant failed-code
0 value seen-changes                     \ DISK-CHANGES when the server asked last, or has written

: disks-changed? ( -- flag ) true abort" only the server for files can use the disks" ;
: check-disks ( -- )
  caller-server server-disks @ 0= abort" this server may not use the disks" ;
: disks-changed-for ( -- flag )
  check-disks  disk-changes dup seen-changes <>  swap to seen-changes ;
0 1 ' disks-changed-for service-by disks-changed?

\ All others get an error from these.
: refuse-disk ( i*x -- ) check-disks  true abort" this server has to use its own words for disks" ;
' drive-read >code @ constant forth-code \ that of all definitions in Forth
4 0 ' refuse-disk service-by drive-read
4 0 ' refuse-disk service-by drive-write
1 0 ' refuse-disk service-by drive-flush
1 1 service drive-writable?
: runs-itself ( xt -- ) forth-code swap >code ! ;      \ In a process, the word is no service any more.

\ ---- Checking a command

: sane-command? { command sector count n -- flag }
  n drive? 0= if false exit then
  command disk-flush = if count 0= exit then
  command disk-read =  command disk-write = or  count 1 buffer-bytes sector-bytes / 1+ within and if
    count sector-bytes * sector n drive on-drive?
  else false then ;
\ Notes a change, too, so that the server does not take its own for that of somebody else.
: allow-command { command n server -- status }
  server server-disks @ 0= abort" this server may not use the disks"
  disk-changes seen-changes <> if changed-code exit then
  command disk-write = if
    n drive-writable? 0= if failed-code exit then
    1 +to disk-changes  disk-changes to seen-changes
  then 0 ;

\ ---- A command for a driver. It has got a message with these numbers, and asks the kernel whether that is
\ right. ADDRESS is a buffer that the sender shares with it, and which the controller can reach after this. The result
\ has the place on the whole disk, and the number by which the driver knows that.

\ A server counts as working until this time, and so does one that waits for it. Otherwise it would seem to hang.
: note-busy { time server | message sender -- }
  time server server-worked !
  server server-process @ message-taken oldest-to to message
  message 0= if server server-process @ message-sent oldest-to to message then
  message 0= if exit then
  message message-from @ to sender
  sender process-exists? if sender process-server @ ?dup if time swap server-worked ! then then ;
: begin-command ( command sector count n address -- sector place status ) refuse-disk ;
: begin-command-for { command sector count n address | sender -- sector place status }
  caller-device drop  current-message message-from @ to sender
  sender 0=  command sector count n sane-command? 0= or if 0 0 failed-code exit then
  n server-of caller-server <> if 0 0 failed-code exit then       \ It is for the disks of another one.
  address buffer-bytes shared-by-sender-for 0= if 0 0 unshared-code exit then
  sender process-exists? if
    sender process-server @ dup 0= abort" this process is not a server"
    command n rot allow-command ?dup if 0 0 rot exit then
  then
  sector n on-whole-disk drive drive-place @  dup 0= if failed-code exit then      \ It was removed.
  address caller device-reaches? 0= if address buffer-bytes 4096 / caller device-may-use then
  uptime disk-patience + caller-server note-busy  0 ;
5 3 ' begin-command-for service-by begin-command
: end-command ( -- ) refuse-disk ;
: end-command-for ( -- ) caller-device drop  uptime caller-server note-busy ;
0 0 ' end-command-for service-by end-command

\ For a driver that is busy with something else, such as starting a controller
: takes-time ( ms -- ) refuse-disk ;
: takes-time-for ( ms -- ) caller-device drop  0 max 30000 min uptime +  caller-server note-busy ;
1 0 ' takes-time-for service-by takes-time

\ ---- The drivers, in the order in which their disks get numbers

structure  cell: disk-server  cell: server-kind  end-structure disk-driver-bytes
16 constant max-disk-drivers
max-disk-drivers disk-driver-bytes table: disk-driver
0 value disk-drivers
: add-disk-driver ( kind device server -- )
  disk-drivers max-disk-drivers = abort" there are too many drivers for disks"
  tuck server-pci !
  disk-drivers disk-driver tuck disk-server ! server-kind !  1 +to disk-drivers ;

: has-disk? { place server -- flag }
  drives 0 ?do
    i drive drive-place @ place =  i drive drive-server @ server = and  i partition? 0= and if true unloop exit then
  loop false ;
: add-disk-part { first sectors whole | new -- } \ of a disk
  first 34 <  sectors 1 < or  first whole drive-size >= or  sectors whole drive-size first - > or
  drives max-drives = or abort" that partition cannot be used"
  drives drive to new  new drive-bytes erase
  whole 1+ new drive-whole !  first new drive-first !  sectors new drive-sectors !  true new drive-allowed !
  1 +to drives ;
: add-disk { item driver | new -- }
  drives max-drives =  item found-place @ 0= or  item found-place @ driver disk-server @ has-disk? or if exit then
  item found-sectors @ 1 < if
    driver server-kind @ nvme-disk = if ." An NVMe disk does not have sectors of 512 bytes, so it is not used." cr then exit
  then
  drives drive to new  new drive-bytes erase
  driver disk-server @ new drive-server !  driver server-kind @ new drive-kind !
  item found-place @ new drive-place !  item found-sectors @ new drive-sectors !
  item found-marks @ 3 and 0<> new drive-allowed !
  item found-marks @ shared-mark and  shared-drive 0< and if drives to shared-drive then
  item found-marks @ data-mark and  data-drive 0< and if drives to data-drive then
  1 +to drives
  item found-first @  data-drive 0< and if
    drives  item found-first @ item found-length @ drives 1- add-disk-part  to data-drive
  then ;
: add-disks-of { driver -- }
  here 0 disk-list driver disk-server @ ask-server drop
  found-bytes / 0 ?do dup driver add-disk found-bytes + loop drop ;
: .kind ( n -- ) case sata-disk of ." SATA" endof  usb-disk of ." USB" endof  ." NVMe" endcase ;
\ A driver that does not work is not replaced by anything.
: try-disks-of { driver -- }
  driver ['] add-disks-of catch if drop ." The driver for " driver server-kind @ .kind ."  disks does not work." cr then ;
\ Adds those that are not in the list yet. All drivers start at the same time.
: find-disks ( -- )
  alone disk-drivers 0 ?do i disk-driver disk-server @ start-server loop
  disk-drivers 0 ?do i disk-driver try-disks-of loop ;
: show-drives ( -- )
  ." disks: " 0 drives 0 ?do i partition? 0= if 1+ then loop .
  data-drive 0< 0= if data-drive partition? if ." and a data partition" then then  cr ;

\ Before the power goes off, an NVMe disk stores what it has in its memory.
: rest-disks ( -- )
  disk-drivers 0 ?do
    i disk-driver server-kind @ nvme-disk = if
      here 0 disk-rest i disk-driver disk-server @ ['] ask-server catch if 2drop 2drop else 2drop drop then
    then
  loop ;
