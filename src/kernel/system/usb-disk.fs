\ USB disks and sticks. Commands are those of SCSI, which describe a request in up to 16 bytes. Each is sent in
\ three steps: a message with the command, the data in one of the directions, and a message from the device
\ that tells how it went.

31 constant request-bytes  13 constant report-bytes
: scsi-request ( -- address ) usb-memory 2048 + ;
: scsi-command ( -- address ) scsi-request 15 + ;
: scsi-report  ( -- address ) usb-memory 2112 + ;
0 value scsi-count

10000 constant disk-patience             \ milliseconds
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

\ A disk is known by its controller, its place there and its model. This stays the same when a controller starts again,
\ also with another driver, while the device gets another place in the table.
: disk-place ( device -- n ) dup dev-name @ 32 lshift  over dev-root @ 20 lshift or  swap dev-route @ or ;
: disk-device { n -- device | 0 }
  max-devices 0 do
    i usb-device  dup dev-used @  over dev-disk @ n 1+ = and if unloop exit then  drop
  loop 0 ;

: run-usb-disk { command sector count n | device -- ok? } \ to or from the buffer
  n disk-device to device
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

: usb-disk? ( n controller -- flag )
  over drive drive-runner @ ['] run-usb-disk =  rot drive drive-port @ rot = and ;
\ A device needs some time before it is ready, and one for memory cards may have none.
: ready? { device | start -- flag }
  uptime to start
  begin
    $00 6 new-command  0 0 for-disk-out device scsi if true exit then
    device scsi-problem nip no-medium = if false exit then
    100 pause-ms  uptime start - 5000 >
  until false ;
true value accepts-disks                 \ while a controller starts
true value adds-disks                    \ Only when the system starts can there be new ones. The others would get other numbers.
: known-disk { device size -- n | -1 }
  drives 0 ?do
    i device dev-controller @ usb-disk?  i drive drive-memory @ device disk-place = and
    i drive drive-sectors @ size = and if i unloop exit then
  loop -1 ;
: add-usb-disk { device | n size -- }
  $12 6 new-command  36 scsi-command 4 + c!
  usb-memory 36 for-disk-in device scsi 0= if device scsi-problem 2drop then
  usb-memory c@ 31 and if exit then      \ something else, such as a DVD drive
  device ready? 0= if exit then
  usb-memory 8 erase  $25 10 new-command
  usb-memory 8 for-disk-in device scsi 0= if exit then
  usb-memory 4 from-big 1+ to size
  usb-memory 4 + 4 from-big sector-bytes <> if exit then
  device size known-disk to n
  n 0< 0= if n 1+ device dev-disk !  exit then
  adds-disks 0=  drives max-drives = or if exit then
  need-buffer  drives to n
  ['] run-usb-disk n drive drive-runner !  device dev-controller @ n drive drive-port !
  device disk-place n drive drive-memory !  size n drive drive-sectors !
  n 1+ device dev-disk !  add-drive 0= if 0 device dev-disk ! then ;

: use-disk-device ( device -- )
  for-disk-in over find-purpose 0<>  for-disk-out 2 pick find-purpose 0<> and  accepts-disks and
  if add-usb-disk else drop then ;
\ If a disk is connected again, or another one at its place, it must not get the commands for the first.
: lose-disk ( n -- ) 0 swap drive drive-memory ! ;
' lose-disk value disk-lost
: forget-disk ( device -- )
  dev-disk @ dup 0<>  accepts-disks 0= and if 1- disk-lost execute else drop then ;
' use-disk-device to use-device
' forget-disk to forget-device

' start-usb catch drop
' settle-usb catch drop
export usb-controllers settle-usb accepts-disks
