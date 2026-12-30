\ Disks for the server that reads files (user/files/server.fs). It gets copies of sectors, and nothing else
\ of the disk or its driver. That stays in the kernel, as the controller writes to memory on its own.
\
\ The server remembers a part of what it has read. When something was written, that may be wrong, and what
\ it reads next would not fit the rest. So it asks before each request, and if a disk is written after
\ that, reading only causes the error CHANGED-CODE until it asks again.

1002 constant changed-code
0 value seen-changes                     \ DISK-CHANGES when the server asked last

: disks-changed? ( -- flag ) true abort" only the server for files can use the disks" ;
: check-disks ( -- )
  caller-server server-disks @ 0= abort" this server may not use the disks" ;
: disks-changed-for ( -- flag )
  check-disks  disk-changes dup seen-changes <>  swap to seen-changes ;
0 1 ' disks-changed-for service-by disks-changed?

: drive-read-for { address bytes sector n | batch -- }
  check-disks  disk-changes seen-changes <> if changed-code throw then
  begin bytes 0> while
    bytes buffer-bytes min to batch
    drive-buffer batch sector n drive-read         \ It is already where it goes.
    drive-buffer address batch to-caller
    batch +to address  batch negate +to bytes  batch sectors +to sector
  repeat ;
4 0 ' drive-read-for service-by drive-read
1 1 service drive-writable?
