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
\ A change that comes between the two lines is found the next time.
: disks-changed-there { process | changes -- next }
  process process-server @ dup if server-disks @ then 0= if 0 exit then
  disk-changes to changes  changes seen-changes <> process 0 nth-number !
  changes to seen-changes  process 0 1 give-numbers? drop  process ;
0 1 ' disks-changed-for service-by disks-changed?  ' disks-changed-there done-there-by

\ All others get an error from these.
: refuse-disk ( i*x -- ) check-disks  true abort" this server has to use its own words for disks" ;
' drive-read >code @ constant forth-code \ that of all definitions in Forth
4 0 ' refuse-disk service-by drive-read
4 0 ' refuse-disk service-by drive-write
1 0 ' refuse-disk service-by drive-flush
1 1 service drive-writable?  for-any-processor
1 1 service drive-size  for-any-processor
: runs-itself ( xt -- ) forth-code swap >code ! ;      \ In a process, the word is no service any more.

\ The list of disks as it is now, for the server for files. The memory belongs to the process then.
: drive-list ( -- address drives data-drive shared-drive ) refuse-disk ;
: drive-list-for { | list -- address n data shared }
  check-disks  drives drive-bytes * service-memory to list
  drives 0 ?do i drive  i drive-bytes * list +  drive-bytes move loop
  list drives drive-bytes * lend drop  drives data-drive shared-drive ;
0 4 ' drive-list-for service-by drive-list
\ That server finds the FAT volumes, and the kernel keeps their number for the next one.
: note-volumes ( count n -- ) refuse-disk ;
: note-volumes-for ( count n -- ) check-disks  dup drive? if drive drive-volumes ! else 2drop then ;
2 0 ' note-volumes-for service-by note-volumes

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
  n gone? if 0 0 failed-code exit then
  sector n on-whole-disk drive drive-place @
  address caller device-reaches? 0= if address buffer-bytes 4096 / caller device-may-use then
  uptime disk-patience + caller-server note-busy  0 ;
\ Another processor can do this if nothing has to change for it, and that is so for nearly all commands that read.
: may-read-there? { process | client -- flag }
  process 0 nth-number @ buffer-bytes process shared-by-client? 0= if false exit then
  process process-taken @ message-client @ dup if process-server @ then to client
  client if client server-disks @ else false then 0=  disk-changes seen-changes <> or if false exit then
  process 4 nth-number @ disk-read <> if false exit then
  disk-read  process 3 nth-number @  process 2 nth-number @  process 1 nth-number @  sane-command? 0= if false exit then
  process 1 nth-number @ dup server-of process process-server @ =  swap gone? 0= and if
    process 0 nth-number @ process device-reaches?
  else false then ;
: begin-command-there { process | n -- next }
  process 5 take-numbers? 0= if 0 exit then
  take-lock process may-read-there? free-lock 0= if 0 exit then     \ The lock keeps the process that has asked.
  process 3 nth-number @  process 1 nth-number @  on-whole-disk to n  process 2 nth-number !
  n drive drive-place @ process 1 nth-number !  0 process 0 nth-number !
  uptime disk-patience + process process-server @ note-busy
  process 5 3 give-numbers? drop  process ;
5 3 ' begin-command-for service-by begin-command  ' begin-command-there done-there-by
: end-command ( -- ) refuse-disk ;
: end-command-for ( -- ) caller-device drop  uptime caller-server note-busy ;
: end-command-there { process | server -- next }
  process process-server @ to server
  server 0= if 0 exit then  server server-pci @ 0= if 0 exit then
  uptime server note-busy  process ;
0 0 ' end-command-for service-by end-command  ' end-command-there done-there-by

\ For a driver that is busy with something else, such as starting a controller
: takes-time ( ms -- ) refuse-disk ;
: takes-time-for ( ms -- ) caller-device drop  0 max 30000 min uptime +  caller-server note-busy ;
1 0 ' takes-time-for service-by takes-time

\ ---- The drivers, in the order in which their disks get numbers

8 8 table: disk-driver-place
0 value disk-drivers
: disk-driver ( n -- server ) disk-driver-place @ ;
: add-disk-driver ( server -- )
  disk-drivers ['] disk-driver-place need-entry !  1 +to disk-drivers ;
' add-disk-driver s" disks" driver-jobs add-name

: known-disk { place server -- n | -1 }
  drives 0 ?do
    i drive drive-place @ place =  i drive drive-server @ server = and  i partition? 0= and if i unloop exit then
  loop -1 ;
\ The number of a removed disk that has come back, maybe at another port or controller. The upper half of its place says which one it is, and is 0
\ for disks that always stay.
: returned-disk { place -- n | -1 }
  place 32 rshift if
    drives 0 ?do
      i drive drive-gone @  i drive drive-place @ 32 rshift place 32 rshift = and if i unloop exit then
    loop
  then -1 ;
: add-entry ( -- n ) drives ['] drive need-entry drive-bytes erase  drives  1 +to drives ;
\ A partition of a disk. One that was there before the disk was removed keeps its number, too.
: disk-part { first sectors whole | n -- n }
  first 34 <  sectors 1 < or  first whole drive-size >= or  sectors whole drive-size first - > or
  abort" that partition cannot be used"
  -1 to n
  drives 0 ?do
    i drive drive-whole @ whole 1+ =  i drive drive-first @ first = and  i drive drive-sectors @ sectors = and if i to n then
  loop
  n 0< if add-entry to n  whole 1+ n drive drive-whole !  first n drive drive-first !  sectors n drive drive-sectors ! then
  true n drive drive-allowed !  n ;
\ The data disk and the one with the shared folder are the first ones that were found. Another one only takes the place of one that was removed,
\ or that has come back without its mark.
: role-free? ( n -- flag ) drive-writable? 0= ;
: add-disk ( item driver -- )
  alone { item driver | n shared-free data-free -- }
  item found-place @ 0= if exit then
  item found-place @ driver known-disk to n
  n 0< if item found-place @ returned-disk to n else n gone? 0= if exit then then
  item found-sectors @ 1 < if
    ." There is " driver server-driver @ driver-disk type ."  without sectors of 512 bytes. It is not used." cr exit
  then
  \ Before the disk is back, as it can be the one that had this role.
  shared-drive role-free? to shared-free  data-drive role-free? to data-free
  n 0< if add-entry to n then
  driver n drive drive-server !  item found-place @ n drive drive-place !  item found-sectors @ n drive drive-sectors !
  false n drive drive-gone !  item found-marks @ 3 and 0<> n drive drive-allowed !
  \ It can have other partitions than before.
  drives 0 ?do i drive drive-whole @ n 1+ = if false i drive drive-allowed ! then loop
  1 +to disk-changes
  shared-free  item found-marks @ shared-mark and 0<> and if n to shared-drive then
  data-free 0= if exit then
  item found-marks @ data-mark and if n to data-drive exit then
  item found-first @ if item found-first @ item found-length @ n disk-part to data-drive then ;
: add-disks-of { driver | next text -- } \ An answer says with which disk the next one goes on.
  begin
    next 1  here 0 disk-list driver ask-with to next  swap to text
    found-bytes / 0 ?do text i found-bytes * + driver add-disk loop
  next 0= until ;
\ A driver that does not work is not replaced by anything.
: try-disks-of { driver -- }
  driver ['] add-disks-of catch if drop ." The driver " driver server-driver @ driver-name count type ."  does not work." cr then ;
\ Adds those that are not in the list yet. All drivers start at the same time. A driver can offer a disk while the others are still asked.
\ It has to wait, so that the order of the disks does not depend on the time that they need.
false value disks-listed  false value disks-waiting
: list-disks ( -- ) disk-drivers 0 ?do i disk-driver try-disks-of loop ;
: find-disks ( -- )
  alone disk-drivers 0 ?do i disk-driver start-server loop
  list-disks  true to disks-listed
  disks-waiting if false to disks-waiting list-disks then ;

\ ---- Disks that are connected or removed later. The drivers tell this on their own.

: new-disk ( item -- ) refuse-disk ;
: new-disk-for ( item -- )
  caller-device drop
  found-bytes borrow drop  disks-listed if caller-server add-disk else drop true to disks-waiting then ;
1 0 ' new-disk-for service-by new-disk
\ It keeps its number, and no other disk gets commands that were meant for this one.
: lose-disk ( place -- ) refuse-disk ;
: lose-disk-for ( place -- )
  caller-device drop  caller-server known-disk dup 0< if drop exit then
  true swap drive drive-gone !  1 +to disk-changes ;
1 0 ' lose-disk-for service-by lose-disk
: show-drives ( -- )
  ." disks: " 0 drives 0 ?do i partition? 0= if 1+ then loop .
  data-drive 0< 0= if data-drive partition? if ." and a data partition" then then  cr ;

\ Before the power goes off, some disks have to store what they have in their memory.
: rest-disks ( -- )
  disk-drivers 0 ?do
    here 0 disk-rest i disk-driver ['] ask-server catch if 2drop 2drop else 2drop drop then
  loop ;
