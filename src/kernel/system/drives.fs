\ Disks. The kernel has a list of them and decides which ones can be written. All else is the work of drivers in user mode,
\ a server for each controller (libraries/disk-driver/disk-driver.fs). They find the disks and tell the kernel. A process has a copy of
\ this list, as of all variables, from the time when it started. The server for files gets a new one after each change.
\
\ The data disk, and the one that tools/run-shared.py makes for the shared folder, can be written. All others can only
\ be read until ALLOW-DRIVE is used, so they cannot be changed by mistake.

512 constant sector-bytes
: sectors ( bytes -- n ) sector-bytes 1- + sector-bytes / ;

\ The system started from the FAT volume whose first sector has this checksum. Without the sector, it is 0. Labels are left to the user.
: volume-mark ( sector -- n ) sector-bytes checksum ;
: mark-if-known ( sector | 0 -- n ) dup if volume-mark then ;
kernel' boot_sector @ mark-if-known constant system-mark

\ ---- What is known about each disk

structure
  cell: drive-server                     \ its driver
  cell: drive-place                      \ a number by which the driver knows it
  cell: drive-whole                      \ for a part of a disk: the number of that disk, + 1, and otherwise 0
  cell: drive-first                      \ and the sector where it begins
  cell: drive-sectors
  cell: drive-allowed                    \ whether it can be written
  cell: drive-gone                       \ whether it was removed. It keeps its number, as it can come back.
  cell: drive-volumes                    \ how many FAT volumes it has had, for their numbers (user/files/fat.fs)
end-structure drive-bytes
8 drive-bytes table: drive
0 value drives                           \ how many there are
-1 value data-drive                      \ the number of the one that user/files/data.fs uses
-1 value shared-drive                    \ the number of the one with the shared folder
: drive? ( n -- flag ) drives u< ;
: partition? ( n -- flag ) drive drive-whole @ 0<> ;
\ The same place on the whole disk
: on-whole-disk ( sector n -- sector n )
  begin dup partition? while drive dup drive-first @ swap drive-whole @ 1- >r + r> repeat ;
: gone? ( n -- flag ) 0 swap on-whole-disk nip drive drive-gone @ ;
: server-of ( n -- server ) 0 swap on-whole-disk nip drive drive-server @ ;

16 4096 * constant buffer-bytes
buffer-bytes 4096 / pages value drive-buffer             \ All data passes through here.

\ What a driver can be asked to do. The numbers of the first ones are the commands of SATA disks.
$25 constant disk-read   $35 constant disk-write   $ea constant disk-flush
1 enum: usb-show disk-list disk-rest
10000 constant disk-patience             \ A disk has this many milliseconds for a command.
0 value commands-by                      \ command sector count n -- ok?
\ Copies sectors to or from the buffer. Only DISK-WRITE changes the disk.
: run-command ( command sector count n -- ok? ) commands-by execute ;

\ ---- What a driver tells about its disks, with one of these for each. The first sector of a disk can begin with a mark,
\ for which all formats have room. Only marked disks can be written.

structure
  cell: found-place                      \ see DRIVE-PLACE
  cell: found-sectors                    \ 0 if it cannot be used, as they do not have SECTOR-BYTES
  cell: found-marks
  cell: found-first                      \ where the partition for a data disk begins, or 0
  cell: found-length
end-structure found-bytes
1 constant shared-mark   2 constant data-mark

\ ---- Reading and writing

0 value data  0 value data-bytes  0 value data-sector    \ what is left to do
0 value batch                            \ as many bytes as fit in the buffer
: on-drive? { bytes sector drive -- flag }
  sector drive drive-sectors @ u> if false exit then
  bytes  drive drive-sectors @ sector - sector-bytes *  u> 0= ;
: fill-buffer ( -- ) \ with zeros to the end of the last sector
  data drive-buffer batch move
  drive-buffer batch +  batch sectors sector-bytes * batch -  erase ;
0 value data-command  0 value used-drive
: move-data ( -- ok? )
  data-bytes data-sector used-drive drive on-drive? 0= if false exit then
  begin data-bytes while
    data-bytes buffer-bytes min to batch
    data-command disk-write = if fill-buffer then
    data-command data-sector batch sectors used-drive run-command 0= if false exit then
    data-command disk-read = if drive-buffer data batch move then
    batch +to data  batch negate +to data-bytes  batch sectors +to data-sector
  repeat true ;
: transfer ( address bytes sector n command -- ok? )
  undisturbed to data-command
  dup drive? 0= if 2drop 2drop false exit then
  to used-drive to data-sector to data-bytes to data
  move-data  0 to data ;                 \ for FORGET, an address that stays would be a use

0 value disk-changes                     \ counts whatever is written, and disks that come and go, for those who remember what they read

\ These have the number of a disk. Sizes are in bytes, but the place is that of a sector.
\ Disks keep what is written in memory of their own at first, and may store it in any order.
\ It is safe after DRIVE-FLUSH.

\ A disk that was removed has the size 0.
: here? ( n -- flag ) dup drive? if gone? 0= else drop false then ;
: drive-size ( n -- sectors ) dup here? if drive drive-sectors @ else drop 0 then ;
: drive-writable? ( n -- flag ) dup here? if drive drive-allowed @ else drop false then ;
: allow-drive ( n -- ) dup drive? if true swap drive drive-allowed ! else drop then ;
: try-write ( address bytes sector n -- ok? )
  dup drive-writable? if 1 +to disk-changes disk-write transfer else 2drop 2drop false then ;
: try-flush ( n -- ok? )
  undisturbed dup drive? if >r disk-flush 0 0 r> run-command else drop false then ;
: drive-read  ( address bytes sector n -- )
  disk-read transfer 0= abort" cannot read from that disk" ;
: drive-write ( address bytes sector n -- ) try-write 0= abort" cannot write to that disk" ;
: drive-flush ( n -- ) try-flush 0= abort" cannot write to that disk" ;

export sector-bytes sectors drives data-drive shared-drive drive-size drive-writable? allow-drive
export drive-read drive-write drive-flush disk-changes volume-mark system-mark
