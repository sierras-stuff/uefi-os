\ USB disks and sticks. Commands are those of SCSI, which describe a request in up to 16 bytes. Each is sent in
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
: reset-disk { device | endpoint -- }
  for-disk-in device find-purpose to endpoint
  $21 $ff 0 endpoint ep-interface @ 0 device control drop ;
: new-command ( code length -- ) \ clears the rest
  scsi-request request-bytes erase  scsi-request 14 + c!  scsi-command c! ;
: big! { n address bytes -- } bytes 0 ?do n  bytes 1- i - 8 * rshift  address i + c! loop ;

10000 constant disk-patience
0 value scsi-missing                     \ how much of the data did not come or go
\ The buffer must not go over a multiple of 64 KiB.
: scsi { buffer length purpose device -- ok? }
  1 +to scsi-count
  $43425355 scsi-request l!  scsi-count scsi-request 4 + l!  length scsi-request 8 + l!
  purpose for-disk-in = if $80 else 0 then scsi-request 12 + c!
  scsi-request request-bytes for-disk-out device disk-patience bulk succeeded <> if
    device reset-disk false exit
  then
  length if
    buffer length purpose device disk-patience bulk
    \ A device refuses the data if it does not like the command, and then says so.
    dup succeeded <> swap stalled <> and if device reset-disk false exit then
    purpose device find-purpose ep-left @ to scsi-missing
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

: run-usb-disk { command sector count n | device -- ok? } \ to or from the buffer
  n drive drive-port @ to device
  device 0= if false exit then
  3 0 do
    command case
      disk-read of $28 endof
      disk-write of $2a endof
      $35 swap                           \ stores what the device has kept in its memory
    endcase 10 new-command
    sector scsi-command 2 + 4 big!  count scsi-command 7 + 2 big!
    drive-buffer count sector-bytes *  command disk-write = if for-disk-out else for-disk-in then  device scsi
    if count 0= scsi-missing 0= or if true exit then then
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
: add-usb-disk { device | new size -- }
  drives max-drives = if exit then
  $12 6 new-command  36 scsi-command 4 + c!
  usb-memory 36 for-disk-in device scsi 0= if device scsi-problem 2drop then
  usb-memory c@ 31 and if exit then      \ something else, such as a DVD drive
  device ready? 0= if exit then
  usb-memory 8 erase  $25 10 new-command
  usb-memory 8 for-disk-in device scsi 0= if exit then
  usb-memory 4 from-big 1+ to size
  usb-memory 4 + 4 from-big sector-bytes <> if exit then
  need-buffer
  drives drive to new
  ['] run-usb-disk new drive-runner !  device new drive-port !  0 new drive-memory !  size new drive-sectors !
  add-drive drop ;

\ The list of disks is for the start only. One that is connected later could change the numbers of the others.
true value accepts-disks
: use-disk-device ( device -- )
  for-disk-in over find-purpose 0<>  for-disk-out 2 pick find-purpose 0<> and  accepts-disks and
  if add-usb-disk else drop then ;
\ Another device may get its place in the table, and must not get its commands.
: forget-disk { device -- }
  drives 0 ?do
    i drive drive-runner @ ['] run-usb-disk =  i drive drive-port @ device = and if 0 i drive drive-port ! then
  loop ;
' use-disk-device to use-device
' forget-disk to forget-device

: show-drives ( -- ) ." disks: " drives . cr ;
' start-usb catch drop
' settle-usb catch drop
show-drives
export usb-controllers settle-usb accepts-disks
