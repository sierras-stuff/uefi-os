\ USB disks and sticks. usb.fs runs them like the other disks (libraries/disk-driver/disk-driver.fs). Commands are those of SCSI, which describe a request in up to 16 bytes. Each is sent in
\ three steps: a message with the command, the data in one of the directions, and a message from the device
\ that tells how it went.

31 constant request-bytes  13 constant report-bytes
: scsi-request ( -- address ) usb-memory 2048 + ;
: scsi-command ( -- address ) scsi-request 15 + ;
: scsi-report  ( -- address ) usb-memory 2112 + ;
0 value scsi-count

\ Starts a request on one of the two channels for data
: bulk { address length purpose device patience | endpoint -- result }
  purpose device find-purpose to endpoint  -1 endpoint ep-code !
  address length 1 >type tell-me or 4 or  endpoint ep-ring put-request
  endpoint ring-bell  endpoint patience await-end
  dup succeeded = over was-short = or if drop succeeded exit then
  dup 0= if -1 endpoint ep-code ! then
  endpoint recover ;
\ The same for any length. A single request cannot go over a multiple of 64 KiB, so there can be several.
0 value bulk-left                        \ how much did not come or go
: bulk-parts { address length purpose device | part result -- result }
  begin
    length  $10000 address $ffff and -  min to part
    address part purpose device disk-patience bulk to result
    purpose device find-purpose ep-left @ length part - + to bulk-left
    result succeeded <> if result exit then
    part +to address  part negate +to length
  length 0= until succeeded ;
: reset-disk { device | endpoint -- }
  for-disk-in device find-purpose to endpoint
  $21 $ff 0 endpoint ep-interface @ 0 device control drop ;
: new-command ( code length -- ) \ clears the rest
  scsi-request request-bytes erase  scsi-request 14 + c!  scsi-command c! ;
: big! { n address bytes -- } bytes 0 ?do n  bytes 1- i - 8 * rshift  address i + c! loop ;

: scsi { buffer length purpose device -- ok? }
  1 +to scsi-count
  $43425355 scsi-request l!  scsi-count scsi-request 4 + l!  length scsi-request 8 + l!
  purpose for-disk-in = if $80 else 0 then scsi-request 12 + c!
  scsi-request request-bytes for-disk-out device disk-patience bulk succeeded <> if
    device reset-disk false exit
  then
  length if
    buffer length purpose device bulk-parts
    \ A device refuses the data if it does not like the command, and then says so.
    dup succeeded <> swap stalled <> and if device reset-disk false exit then
  then
  scsi-report report-bytes erase
  scsi-report report-bytes for-disk-in device disk-patience bulk succeeded <> if
    scsi-report report-bytes for-disk-in device disk-patience bulk succeeded <> if device reset-disk false exit then
  then
  scsi-report l@ $53425355 =  scsi-report 4 + l@ scsi-count $ffffffff and = and 0=
  scsi-report 12 + c@ 1 > or if device reset-disk false exit then
  scsi-report 12 + c@ 0= ;

\ Why the last command failed: a number for the kind of problem, and one for the details
: scsi-problem { device -- kind details }
  usb-memory 18 erase  $03 6 new-command  18 scsi-command 4 + c!
  usb-memory 18 for-disk-in device scsi drop
  usb-memory 2 + c@ 15 and  usb-memory 12 + c@ ;
5 constant unknown-command  $3a constant no-medium

\ The kernel knows a disk by a number that stays the same when the driver starts again, while the device can get another place in
\ the table. The upper half follows from its model, its serial number and its size, so that the kernel recognises a disk that comes back at another
\ port. Two sticks can be the same in all of this, so the lower half is the port.
\ Without a serial number, this is the checksum of nothing. Its text begins with the length. $0409 stands for English, as in most devices.
: serial-sum { device | index -- n }
  1 18 device read-description if usb-memory 16 + c@ else 0 then to index
  usb-memory 255 erase
  index if $80 6 $300 index or $0409 255 device control drop then  usb-memory 255 checksum ;
3 cells buffer: disk-facts
: disk-place { device sectors -- n }
  device dev-name @ disk-facts !  device serial-sum disk-facts cell+ !  sectors disk-facts 2 cells + !
  disk-facts 3 cells checksum 32 lshift  device dev-root @ 20 lshift or  device dev-route @ or ;
: disk-device { place -- device | 0 }
  ['] usb-device room-of 0 do
    i usb-device  dup dev-used @  over dev-disk @ place = and if unloop exit then  drop
  loop 0 ;

: run-usb-disk { command sector count place | device -- ok? } \ to or from the buffer
  place disk-device to device
  device 0= if false exit then
  3 0 do
    command case
      disk-read of $28 endof
      disk-write of $2a endof
      $35 swap                           \ stores what the device has kept in its memory
    endcase 10 new-command
    sector scsi-command 2 + 4 big!  count scsi-command 7 + 2 big!
    drive-buffer count sector-bytes *  command disk-write = if for-disk-out else for-disk-in then  device scsi
    if count 0= bulk-left 0= or if true exit then then
    device scsi-problem drop unknown-command = if
      command disk-flush = exit          \ Many sticks store everything at once, and do not know this.
    then
  loop false ;

\ A device needs some time before it is ready, and one for memory cards may have none.
: ready? { device | start -- flag }
  uptime to start
  begin
    $00 6 new-command  0 0 for-disk-out device scsi if true exit then
    device scsi-problem nip no-medium = if false exit then
    100 pause-ms  uptime start - 5000 >
  until false ;
false value disks-untold                 \ whether the kernel has to be told about a new one
: add-usb-disk { device | size -- }
  $12 6 new-command  36 scsi-command 4 + c!
  usb-memory 36 for-disk-in device scsi 0= if device scsi-problem 2drop then
  usb-memory c@ 31 and if exit then      \ something else, such as a DVD drive
  device ready? 0= if exit then
  usb-memory 8 erase  $25 10 new-command
  usb-memory 8 for-disk-in device scsi 0= if exit then
  usb-memory 4 from-big 1+ to size
  usb-memory 4 + 4 from-big sector-bytes <> if exit then
  device size disk-place device dev-disk !  device dev-disk @ size add-own-disk
  true to disks-untold ;

: use-disk-device ( device -- )
  for-disk-in over find-purpose 0<>  for-disk-out 2 pick find-purpose 0<> and  if add-usb-disk else drop then ;
: forget-disk-device ( device -- ) dev-disk @ ?dup if dup drop-own-disk lose-disk then ;
' use-disk-device to use-disk
' forget-disk-device to forget-disk
