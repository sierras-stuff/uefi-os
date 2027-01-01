\ USB keyboards and mice. They send reports: a keyboard which keys are held, and a mouse how far it has moved.
\ system/usb-devices.fs finds them. The controller asks each for its next report, and causes an interrupt when there
\ is one.
\
\ As for older keyboards (ps2.fs), the interrupt only looks for Ctrl-C and keeps the report. The driver in user
\ mode (user/drivers/usb-input.fs) turns it into keys and movements.

\ ---- Keeping reports

\ Both kinds are kept with a fixed size. A report is kept completely or not at all.
: keep-report { report length source -- }
  length 2* kept-room > if exit then
  length 0 ?do report i + c@ source keep-byte loop ;
\ The driver waits for the interrupt of the older keyboard, so this counts one.
1 constant keyboard-irq
: wake-driver ( -- ) 1 keyboard-irq irq-state irq-arrived +! ;

\ A report has a byte with the modifiers, an unused one, and the numbers of up to six keys that are held.
8 constant report-size
$11 constant either-control              \ in the first byte
6 constant c-number
: c-place { report -- address | 0 }
  report report-size + report 2 + ?do i c@ c-number = if i exit then loop 0 ;

\ If Ctrl-C stops a command, the driver must not see the c. The reports show it until it is released.
0 constant c-released  1 constant c-held  2 constant c-hidden
: check-ctrl-c { report state | place -- }
  report c-place to place
  place 0= if c-released state ! exit then
  state @ c-released = if
    c-held state !
    report c@ either-control and if press-ctrl-c 0= if c-hidden state ! then then
  then
  state @ c-hidden = if 0 place c! then ;

\ Bytes for the buttons, the movement right and down, and that of the wheel, which some mice do not have. A mouse
\ that moves while nothing takes the reports must leave room for keys.
4 constant movement-size
create movement-report movement-size allot
: keep-movement { report length -- }
  length 3 <  kept-room kept-size 2/ < or if exit then
  movement-report movement-size erase
  report movement-report length movement-size min move
  movement-report movement-size usb-mouse keep-report ;

\ ---- The ring of a keyboard or a mouse. Its requests never end, as the last one leads back to the first and all of them
\ stay valid. So the device can always send its next report, even while its driver gets no time. The page with the ring and
\ the reports belongs to the kernel, and is never freed. An interrupt could still look at it.

16 constant max-inputs
structure
  cell: input-page                       \ a ring, and after it the reports
  cell: input-controller                 \ or 0 if it is not used
  cell: input-purpose
  cell: input-packet                     \ the size of a report
  cell: input-c                          \ see CHECK-CTRL-C
end-structure input-bytes
max-inputs input-bytes table: usb-input
1024 constant reports-start
: report-count ( input -- n ) 4096 reports-start - swap input-packet @ 1 max / 31 min ;
: report-place ( n input -- address ) tuck input-packet @ *  reports-start +  swap input-page @ + ;
: unused-input ( -- input )
  max-inputs 0 do i usb-input input-controller @ 0= if i usb-input unloop exit then loop
  true abort" there are too many USB keyboards and mice" ;
: new-input { packet purpose controller | input place -- input }
  unused-input to input
  packet 1 max 1024 min input input-packet !  purpose input input-purpose !  c-released input input-c !
  input input-page @ 0= if 1 kernel-pages input input-page ! then
  input input-page @ 4096 erase
  input report-count 0 do
    i input input-page @ trb to place
    i input report-place place trb-address !  input input-packet @ place trb-status l!
    1 >type tell-me or 4 or 1 or place trb-control l!
  loop
  input report-count input input-page @ trb to place
  input input-page @ place trb-address !  6 >type 1 or place trb-control l!
  controller input input-controller !  input ;

: keep-keys { report input -- }
  report 2 + c@ 1 = if exit then         \ More keys are held than the keyboard can tell apart.
  report  input input-c  check-ctrl-c
  report report-size  input 0 usb-input - input-bytes / usb-keyboards +  keep-report ;
: keep-input { report length input -- }
  input input-purpose @ for-keyboard = if
    length report-size < if exit then  report input keep-keys
  else report length keep-movement then
  wake-driver ;
\ If a keyboard is removed while keys are held, they are released. An empty report says so.
create no-keys report-size allot  no-keys report-size erase
: drop-input { input -- }
  interrupts-off
  input input-purpose @ for-keyboard = if no-keys input keep-keys  wake-driver then
  0 input input-controller !
  interrupts-on ;

: input-with { address controller | input -- input | 0 } \ whose ring has this request
  max-inputs 0 do
    i usb-input to input
    input input-controller @ controller =  address input input-page @ -  input report-count 16 * u<  and
    if input exit then
  loop 0 ;
\ This is for each event, in the interrupt. What failed is left for the driver, which can wait.
: take-report { event controller | input n -- taken? }
  event trb-control l@ 10 rshift 63 and 32 <> if false exit then
  event trb-address @ controller input-with to input  input 0= if false exit then
  event trb-status l@ 24 rshift dup succeeded <> swap was-short <> and if false exit then
  event trb-address @ input input-page @ - 16 / to n
  n input report-place  input input-packet @ event trb-status l@ $ffffff and -  input keep-input  true ;
: sort-event { event controller -- }
  event controller take-report 0= if event controller use-event then ;

\ ---- What their driver does

: kernel-input-ring { endpoint -- }
  endpoint ep-packet @ endpoint ep-purpose @ endpoint ep-device @ dev-controller @ new-input input-page @
  endpoint ep-ring ring-memory !  0 endpoint ep-ring ring-index !  1 endpoint ep-ring ring-cycle ! ;
: drop-kernel-ring { endpoint | input -- }
  max-inputs 0 do
    i usb-input to input
    input input-controller @ 0<>  input input-page @ endpoint ep-ring ring-memory @ = and if input drop-input then
  loop ;
: start-reports { endpoint device -- }
  $21 11 0 endpoint ep-interface @ 0 device control drop           \ the simple kind of report
  $21 10 0 endpoint ep-interface @ 0 device control drop           \ and only after a change
  endpoint ring-bell ;
: use-input-device { device -- }
  device dev-endpoints @ 0 ?do
    i device >endpoint input? if i device >endpoint device start-reports then
  loop ;
: repair-input ( device -- )
  undisturbed { device -- }
  device dev-endpoints @ 0 ?do
    i device >endpoint  dup input? if dup ep-failures @ else 0 then
    if dup recover  0 over ep-failures !  dup ring-bell then drop
  loop ;
: use-any-device ( device -- ) dup use-disk-device use-input-device ;

\ ---- The interrupt. PCI cards send it as a message: they write to an address of the interrupt controller. What to write is
\ in their settings, or for the newer variant in a table in their memory.

13 constant usb-irq
5 constant message-kind  $11 constant message-table-kind
: find-ability { kind device | place -- place | 0 } \ in a list that starts at $34
  device 4 pci@ $100000 and 0= if 0 exit then
  device $34 pci@ 252 and to place
  48 0 do
    place 0= if 0 exit then
    device place pci@ 255 and kind = if place exit then
    device place pci@ 8 rshift 252 and to place
  loop 0 ;
: message-address ( -- n ) this-cpu 12 lshift $fee00000 or ;
: use-message { vector device place | control -- }
  device place pci@ to control
  message-address device place 4 + pci!
  control $800000 and if                 \ The address has 64 bits.
    0 device place 8 + pci!  vector device place 12 + pci!
  else vector device place 8 + pci! then
  control $700000 invert and $10000 or  device place pci! ;
: use-message-table { vector device place | entry -- }
  device place 4 + pci@ to entry
  device entry 7 and device-area entry -8 and +  16 map-device to entry
  device place pci@ $c0000000 or  device place pci!        \ on, but nothing is sent yet
  message-address entry l!  0 entry 4 + l!  vector entry 8 + l!  0 entry 12 + l!
  device place pci@ $40000000 invert and  device place pci! ;
: connect-message { vector device | place -- ok? }
  message-kind device find-ability to place
  place if vector device place use-message else
    message-table-kind device find-ability to place
    place 0= if false exit then  vector device place use-message-table
  then
  device 4 pci@ $ffff and $400 or  device 4 pci!  true ;   \ not over a wire as well

: usb-interrupt ( -- )
  usb-controllers 0 ?do
    i usb-controller dup usb-listens @ if
      8 over usb-registers @ 4 + l!  3 over usb-interrupter @ l!    \ This one has been noticed.
      dup new-event? if true over usb-heard ! then
      dup use-events  events-seen
    else drop then
  loop ;
: poll-safely ( -- ) interrupts-off poll-usb interrupts-on ;
: connect-messages ( -- )
  ['] usb-interrupt usb-irq cells irq-words + !  usb-irq (connect-interrupt) { vector }
  usb-controllers 0 ?do
    vector i usb-controller usb-pci @ connect-message i usb-controller usb-messages !
  loop ;

\ ---- A task looks for new devices, and does what an interrupt cannot do.

10 constant usb-pause  250 constant port-interval  1000 constant hub-interval
0 value ports-seen  0 value hubs-seen
: repair-inputs ( -- )
  max-devices 0 do i usb-device dup dev-slot @ if repair-input else drop then loop ;
: tend-usb ( -- )
  uptime ports-seen - port-interval > if look-at-controllers repair-inputs  uptime to ports-seen then
  uptime hubs-seen - hub-interval > if look-at-hubs  uptime to hubs-seen then ;
0 value usb-task
: run-usb ( -- ) begin poll-safely  ['] tend-usb catch drop  usb-pause ms again ;

' sort-event to event-user
' poll-safely to usb-poller
' kernel-input-ring to input-ring
' drop-kernel-ring to drop-input-ring
' use-any-device to use-device

\ Starts a controller again in the kernel. Its disks keep their numbers. The task must not find them in between, as it
\ does not look for disks.
: restart-controller ( controller -- )
  undisturbed dup reset-controller dup forget-controller run-controller
  false to adds-disks  true to accepts-disks  settle-usb  false to accepts-disks ;
: drive-usb ( controller -- )
  restart-controller  usb-task 0= if ['] run-usb start-task to usb-task then ;
: start-usb-input ( -- )
  usb-controllers if connect-messages then
  usb-controllers 0 ?do i usb-controller drive-usb loop ;
start-usb-input

\ ---- What is connected

: .place { device -- } device dev-parent @ ?dup if recurse ." ." then  device dev-port @ 0 .r ;
: .speed ( n -- )
  case full-speed of ." full" endof low-speed of ." low" endof high-speed of ." high" endof ." super" endcase
  ."  speed" ;
: .purpose ( n -- )
  case for-disk-in of ."  disk" endof for-keyboard of ."  keyboard" endof for-mouse of ."  mouse" endof endcase ;
: 4-digits ( n -- ) \ in base 16
  16 0 do dup 12 i - rshift 15 and  dup 9 > if 39 + then  [char] 0 + emit 4 +loop drop ;
: .device { device -- }
  ." port " device .place ." : " device dev-name @ dup 4-digits ." :" 16 rshift 4-digits
  ."  " device dev-speed @ .speed
  device dev-slot @ 0= if ."  does not work" then
  device dev-hub-ports @ if ."  hub" then
  device dev-endpoints @ 0 ?do i device >endpoint ep-purpose @ .purpose loop  cr ;
: usb ( -- )
  usb-controllers 0= if ." There is no USB controller." cr exit then
  max-devices 0 do i usb-device dup dev-used @ if .device else drop then loop ;

forth-list move-words usb
