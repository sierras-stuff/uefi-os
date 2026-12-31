\ Disks. Each has a driver, for SATA (sata.fs) or USB (usb-disk.fs), which moves sectors between the disk
\ and one buffer. This file has the rest, which is the same for both. All that touches a controller is
\ UNDISTURBED, because it would go on with a command that nothing waits for any more.
\
\ The data disk, and the one that tools/run-shared.py makes for the shared folder, can be written. All others can only
\ be read until ALLOW-DRIVE is used, so they cannot be changed by mistake.

512 constant sector-bytes
: sectors ( bytes -- n ) sector-bytes 1- + sector-bytes / ;

\ ---- What is known about each disk

9 constant max-drives                    \ a name of a file has one digit for it
structure
  cell: drive-runner                     \ the word of its driver, see RUN-COMMAND
  cell: drive-port                       \ address of its registers, or the USB device
  cell: drive-memory                     \ a page for its commands, if the driver needs one
  cell: drive-sectors
  cell: drive-allowed                    \ whether it can be written
end-structure drive-bytes
max-drives drive-bytes table: drive
0 value drives                           \ how many there are
-1 value data-drive                      \ the number of the one that user/files/data.fs uses
-1 value shared-drive                    \ the number of the one with the shared folder
: drive? ( n -- flag ) drives u< ;

16 4096 * constant buffer-bytes
0 value drive-buffer                     \ all data passes through here
\ It begins at a multiple of 64 KiB, as a USB controller cannot go over one with a single request. It is
\ allocated when the first disk is found. Some controllers can only reach the first 4 GiB.
: need-buffer ( -- )
  drive-buffer if exit then
  buffer-bytes 4096 / 2* pages dup 0= abort" there is no memory for the disks"
  buffer-bytes 1- + buffer-bytes negate and to drive-buffer ;
: beyond-32-bits? ( address -- flag ) $ffffffff u> ;

\ What a driver can be asked to do. The numbers are the commands of SATA disks.
$25 constant disk-read   $35 constant disk-write   $ea constant disk-flush
\ Copies sectors to or from the buffer. Only DISK-WRITE changes the disk.
: run-command { command sector count n -- ok? }
  command sector count n  n drive drive-runner @ execute ;

\ A driver that has found a disk fills in number DRIVES of the table and calls this. Disks with one of two
\ marks can be written. The format has room for a name in front of what describes the disk.
: exactly? ( address text length -- flag ) drop @ swap @ = ;     \ for eight characters
: add-drive ( -- ok? ) \ if it can be read
  drives drive { new }
  false new drive-allowed !
  disk-read 0 1 drives run-command 0= if false exit then
  drive-buffer 3 + s" UEFIOSRW" exactly?  dup new drive-allowed !
  shared-drive 0< and if drives to shared-drive then
  drive-buffer 3 + s" UEFIOSDB" exactly?  dup if true new drive-allowed ! then
  data-drive 0< and if drives to data-drive then
  1 +to drives true ;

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

0 value disk-changes                     \ counts whatever is written, for those who remember what they read

\ These have the number of a disk. Sizes are in bytes, but the place is that of a sector.
\ Disks keep what is written in memory of their own at first, and may store it in any order.
\ It is safe after DRIVE-FLUSH.

: drive-size ( n -- sectors ) dup drive? if drive drive-sectors @ else drop 0 then ;
: drive-writable? ( n -- flag ) dup drive? if drive drive-allowed @ else drop false then ;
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
export drive-read drive-write drive-flush disk-changes
