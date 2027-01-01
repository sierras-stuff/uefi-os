\ What the drivers of disks have in common. Each controller has a server of its own, which starts it,
\ finds the disks and answers messages about them: the commands of common/system/disks.fs, and DISK-LIST, for which
\ it looks at the first sector and the partitions of each disk. The kernel does not touch the controllers.
\
\ A driver uses the words for disks with a list of its own, which has only its disks.

default-words system-words internals driver-words internals
part disk-driver-words

0 value own-buffer                       \ for what the driver itself reads
: nothing-to-store ( -- ) ;
' nothing-to-store value disk-rester     \ stores what the controller has in its memory
0 value disk-runner                      \ command sector count place -- ok?: to or from DRIVE-BUFFER
: own-command { command sector count n -- ok? }
  own-buffer to drive-buffer  command sector count  n drive drive-place @  disk-runner execute ;
true value far-memory?                   \ whether the controller reaches more than 4 GiB. That of a process can be anywhere.
: reaches? ( address -- flag ) beyond-32-bits? 0= far-memory? or ;
: begin-own-disks ( runner -- ) \ when the controller has been reset
  to disk-runner  ['] own-command to commands-by  ['] drive-read runs-itself  ['] drive-size runs-itself
  0 to drives
  buffer-bytes 4096 / device-pages dup to own-buffer to drive-buffer
  own-buffer reaches? 0= abort" a controller for disks cannot reach the memory" ;

: own-disk { place -- n | -1 } drives 0 ?do i drive drive-place @ place = if i unloop exit then loop -1 ;
: add-own-disk { place sectors | n -- } \ If SECTORS is 0, the disk cannot be used.
  place own-disk to n  n 0< if 0 own-disk to n then      \ That of a removed one is free.
  n 0< if drives to n  1 +to drives then
  n ['] drive need-entry drive-bytes erase  place n drive drive-place !  sectors n drive drive-sectors ! ;
: drop-own-disk ( place -- ) own-disk dup 0< if drop else 0 swap drive drive-place ! then ;

\ ---- The list for the kernel. Of all partitions for a data disk, only the first one that has been prepared counts.

mail-size found-bytes / constant disks-at-once         \ as many as fit in an answer
disks-at-once found-bytes * buffer: found-disks
0 value found-disk
: marked? ( text length -- flag ) drive-buffer 3 + -rot exactly? ;
: note-data-part { entry n | first size -- }
  found-disk found-first @ if exit then
  entry n data-part 0= if exit then to size to first
  disk-read first 1 n run-command if
    s" UEFIOSDB" marked? if first found-disk found-first !  size found-disk found-length ! then
  then ;
: describe-disk { n item -- ok? }
  item to found-disk  item found-bytes erase
  n drive drive-place @ item found-place !  n drive drive-sectors @ item found-sectors !
  item found-place @ 0= if false exit then
  item found-sectors @ 0= if true exit then
  disk-patience 2* takes-time
  disk-read 0 1 n run-command 0= if false exit then
  s" UEFIOSRW" marked? if shared-mark item found-marks ! then
  s" UEFIOSDB" marked? if data-mark item found-marks ! then
  drive-buffer gpt? if n ['] note-data-part ['] each-partition catch if 2drop then then  true ;
: list-own-disks { first | item -- text length n } \ from this number on. N is the one to go on with, or 0
  found-disks to item
  drives first ?do
    item found-disks - found-bytes / disks-at-once = if found-disks item over - i exit then
    i item describe-disk if found-bytes +to item then
  loop  found-disks item over - 0 ;

\ For a disk that is connected later. The kernel asks for the list only once.
: tell-disk ( place -- )
  own-disk dup 0< if drop exit then  found-disks describe-disk if found-disks new-disk then ;

\ ---- Messages

: run-disk-command ( -- status )
  0 number 1 number 2 number 3 number 4 number begin-command { sector place status }
  status if status exit then
  4 number to drive-buffer
  drive-buffer reaches? if 0 number sector 2 number place disk-runner execute else false then  end-command
  if 0 else failed-code then ;
: disk-reply ( text length code -- text length status )
  { code } begin-request
  code disk-list = if 0 number list-own-disks exit then
  code disk-rest = if disk-rester execute 0 no-text exit then
  run-disk-command no-text ;
