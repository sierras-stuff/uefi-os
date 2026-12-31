\ USB keyboards and mice. They send reports: a keyboard which keys are held, and a mouse how far it has moved.
\ system/usb.fs has found them. The controller asks each for its next report, and causes an interrupt when there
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

2048 constant c-state                    \ The buffer of a keyboard has this cell here.
: device-number ( endpoint -- n ) ep-device @ 0 usb-device - device-bytes / ;
: keep-keys { report endpoint -- }
  report 2 + c@ 1 = if exit then         \ More keys are held than the keyboard can tell apart.
  report  endpoint ep-buffer @ c-state +  check-ctrl-c
  report report-size  endpoint device-number usb-keyboards +  keep-report ;

\ Bytes for the buttons, the movement right and down, and that of the wheel, which some mice do not have. A mouse
\ that moves while nothing takes the reports must leave room for keys.
4 constant movement-size
create movement-report movement-size allot
: keep-movement { report length -- }
  length 3 <  kept-room kept-size 2/ < or if exit then
  movement-report movement-size erase
  report movement-report length movement-size min move
  movement-report movement-size usb-mouse keep-report ;

\ ---- Reports

: ask-report { endpoint -- }
  -1 endpoint ep-code !
  endpoint ep-buffer @  endpoint ep-packet @ 1024 min  1 >type tell-me or 4 or  endpoint ep-ring put-request
  endpoint ring-bell ;
\ This runs in the interrupt, where it cannot wait. So the task below has to repair what failed.
: use-report { endpoint | report length -- }
  endpoint ep-code @ dup succeeded <> swap was-short <> and if 1 endpoint ep-failures +! exit then
  0 endpoint ep-failures !
  endpoint ep-buffer @ to report  endpoint ep-packet @ 1024 min endpoint ep-left @ - to length
  endpoint ep-purpose @ for-keyboard = if
    length report-size < 0= if report endpoint keep-keys then
  else report length keep-movement then
  wake-driver
  endpoint ask-report ;

: start-reports { endpoint device -- }
  1 new-pages endpoint ep-buffer !
  $21 11 0 endpoint ep-interface @ 0 device control drop           \ the simple kind of report
  $21 10 0 endpoint ep-interface @ 0 device control drop           \ and only after a change
  ['] use-report endpoint ep-handler !
  interrupts-off  endpoint ask-report  interrupts-on ;
: input? ( endpoint -- flag ) ep-purpose @ dup for-keyboard = swap for-mouse = or ;
: use-input-device { device -- }
  device dev-endpoints @ 0 ?do
    i device >endpoint input? if i device >endpoint device start-reports then
  loop ;

: repair-input ( device -- )
  undisturbed { device -- }
  device dev-endpoints @ 0 ?do
    i device >endpoint  dup input? if dup ep-failures @ else 0 then
    if dup recover  0 over ep-failures !  interrupts-off dup ask-report interrupts-on then drop
  loop ;
\ If a keyboard is removed while keys are held, they are released. An empty report says so.
create no-keys report-size allot  no-keys report-size erase
: release-keys { device | endpoint -- }
  for-keyboard device find-purpose to endpoint
  endpoint 0= if exit then  endpoint ep-buffer @ 0= if exit then
  interrupts-off  no-keys endpoint keep-keys  wake-driver  interrupts-on ;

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
    i usb-controller
    8 over usb-registers @ 4 + l!  3 over usb-interrupter @ l!    \ This one has been noticed.
    dup use-events  events-seen
  loop ;
: poll-safely ( -- ) interrupts-off poll-usb interrupts-on ;
false value usb-needs-polling            \ if a controller cannot interrupt
: allow-interrupts ( -- )
  ['] usb-interrupt usb-irq cells irq-words + !  usb-irq (connect-interrupt) { vector }
  usb-controllers 0 ?do
    vector i usb-controller usb-pci @ connect-message if
      2 i usb-controller usb-interrupter @ bits-on  4 i usb-controller usb-registers @ bits-on
    else true to usb-needs-polling then
  loop ;

\ ---- A task looks for new devices, and does what an interrupt cannot do.

10 constant usb-pause  250 constant port-interval  1000 constant hub-interval
0 value ports-seen  0 value hubs-seen
: repair-inputs ( -- )
  max-devices 0 do i usb-device dup dev-slot @ if repair-input else drop then loop ;
: tend-usb ( -- )
  usb-needs-polling if poll-safely then
  uptime ports-seen - port-interval > if look-at-controllers repair-inputs  uptime to ports-seen then
  uptime hubs-seen - hub-interval > if look-at-hubs  uptime to hubs-seen then ;
: run-usb ( -- ) begin ['] tend-usb catch drop  usb-pause ms again ;

: use-any-device ( device -- ) dup use-disk-device use-input-device ;
: forget-any-device ( device -- ) dup forget-disk release-keys ;
: start-usb-input ( -- )
  ['] poll-safely to usb-poller
  ['] use-any-device to use-device  ['] forget-any-device to forget-device
  allow-interrupts
  max-devices 0 do i usb-device dup dev-slot @ if use-input-device else drop then loop
  ['] run-usb start-task drop ;
: start-if-needed ( -- ) usb-controllers if start-usb-input then ;
start-if-needed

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
