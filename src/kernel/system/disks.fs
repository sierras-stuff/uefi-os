\ Disks for the server that reads and writes files (user/files/server.fs). It runs DRIVE-READ and the like itself, and
\ only their commands go to the drivers. These are servers, too (user/drivers/disks.fs), or the kernel if a server does not work.
\ In both cases, the kernel decides here whether the server may do that, as it has the list of disks that can be written.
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
: server-of ( n -- server | 0 ) 0 swap on-whole-disk nip drive drive-server @ ;
\ Notes a change, too, so that the server does not take its own for that of somebody else.
: allow-command { command n server -- status }
  server server-disks @ 0= abort" this server may not use the disks"
  disk-changes seen-changes <> if changed-code exit then
  command disk-write = if
    n drive-writable? 0= if failed-code exit then
    1 +to disk-changes  disk-changes to seen-changes
  then 0 ;

\ ---- A command for a disk that the kernel drives. ADDRESS is the buffer of the server.

: run-at-once ( command sector count n -- ok? ) undisturbed run-command ;
: drive-command ( command sector count n address -- status ) refuse-disk ;
: drive-command-for { command sector count n address | bytes ok -- status }
  check-disks
  command sector count n sane-command? 0= if failed-code exit then
  n server-of if failed-code exit then     \ The kernel must not wait for another server here.
  command n caller-server allow-command ?dup if exit then
  count sector-bytes * to bytes
  command disk-write = if address drive-buffer bytes caller copy-from-process then
  command sector count n run-at-once to ok
  ok command disk-read = and if drive-buffer address bytes to-caller then
  uptime caller-server server-worked !   \ A server with much to do does not count as one that hangs.
  ok if 0 else failed-code then ;
5 1 ' drive-command-for service-by drive-command

patience-ms nvme-patience max constant disk-patience
\ ---- A command for a driver in user mode. It has got a message with these numbers, and asks the kernel whether that is
\ right. ADDRESS is a buffer that the sender shares with it, and which the controller can reach after this. The result
\ is the place on the whole disk.

: note-worked ( time -- ) \ for the driver and for whoever waits for it
  dup caller-server server-worked !
  current-message message-from @ dup process-exists? if process-server @ else drop 0 then
  ?dup if server-worked ! else drop then ;
: begin-command ( command sector count n address -- sector n status ) refuse-disk ;
: begin-command-for { command sector count n address | sender -- sector n status }
  caller-device drop  current-message message-from @ to sender
  sender 0=  command sector count n sane-command? 0= or if 0 0 failed-code exit then
  n server-of caller-server <> if 0 0 failed-code exit then       \ It is for the disks of another one.
  address buffer-bytes shared-by-sender-for 0= if 0 0 unshared-code exit then
  sender process-exists? if
    sender process-server @ dup 0= abort" this process is not a server"
    command n rot allow-command ?dup if 0 0 rot exit then
  then
  address caller device-reaches? 0= if address buffer-bytes 4096 / caller device-may-use then
  \ A disk has this much time before the command fails, and the driver must not count as one that hangs until then.
  uptime disk-patience + note-worked
  sector n on-whole-disk 0 ;
5 3 ' begin-command-for service-by begin-command
: end-command ( -- ) refuse-disk ;
: end-command-for ( -- ) caller-device drop  uptime note-worked ;
0 0 ' end-command-for service-by end-command
