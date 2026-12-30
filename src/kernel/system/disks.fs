\ Disks for the server that reads and writes files (user/files/server.fs). It gets and gives copies of
\ sectors. The driver stays in the kernel, as the controller writes to memory on its own, and so does the
\ list of disks that can be written.
\
\ The server remembers a part of what it has read. When somebody else has written something, that may be
\ wrong, and what it reads next would not fit the rest. So it asks before each request, and if a disk is
\ written by others after that, these words only cause the error CHANGED-CODE until it asks again.

1002 constant changed-code
0 value seen-changes                     \ DISK-CHANGES when the server asked last, or has written

: disks-changed? ( -- flag ) true abort" only the server for files can use the disks" ;
: check-disks ( -- )
  caller-server server-disks @ 0= abort" this server may not use the disks" ;
: disks-changed-for ( -- flag )
  check-disks  disk-changes dup seen-changes <>  swap to seen-changes ;
0 1 ' disks-changed-for service-by disks-changed?

\ Notes the time afterwards, so that a server with much to do does not count as one that hangs.
: use-disk ( i*x xt -- j*x )
  check-disks  disk-changes seen-changes <> if changed-code throw then
  catch  uptime caller-server server-worked !  throw ;

: read-sectors { address bytes sector n | batch -- }
  begin bytes 0> while
    bytes buffer-bytes min to batch
    drive-buffer batch sector n drive-read         \ It is already where it goes.
    drive-buffer address batch to-caller
    batch +to address  batch negate +to bytes  batch sectors +to sector
  repeat ;
: write-sectors { address bytes sector n | batch -- }
  begin bytes 0> while
    bytes buffer-bytes min to batch
    address drive-buffer batch caller copy-from-process
    drive-buffer batch sector n drive-write
    disk-changes to seen-changes
    batch +to address  batch negate +to bytes  batch sectors +to sector
  repeat ;
: drive-read-for  ( address bytes sector n -- ) ['] read-sectors use-disk ;
: drive-write-for ( address bytes sector n -- ) ['] write-sectors use-disk ;
: drive-flush-for ( n -- ) ['] drive-flush use-disk ;
4 0 ' drive-read-for  service-by drive-read
4 0 ' drive-write-for service-by drive-write
1 0 ' drive-flush-for service-by drive-flush
1 1 service drive-writable?
