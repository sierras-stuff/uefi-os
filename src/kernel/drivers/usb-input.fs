\ USB keyboards and mice. They send reports: a keyboard which keys are held, and a mouse how far it has moved.
\ system/usb.fs has found them. The controller asks each for its next report, and causes an interrupt when there
\ is one.
\
\ The numbers of keys are changed to the codes of older keyboards and join them in the queue of ps2.fs. The
\ driver there turns both into characters, and Ctrl-C works in the same way.

\ ---- Keys

4 constant first-key                     \ The numbers before it are errors.
$80 constant after-extended              \ in this table: $e0 comes before the code
hex
create key-codes
  1e c, 30 c, 2e c, 20 c, 12 c, 21 c, 22 c, 23 c, 17 c, 24 c, 25 c, 26 c, 32 c,  \ the letters
  31 c, 18 c, 19 c, 10 c, 13 c, 1f c, 14 c, 16 c, 2f c, 11 c, 2d c, 15 c, 2c c,
  02 c, 03 c, 04 c, 05 c, 06 c, 07 c, 08 c, 09 c, 0a c, 0b c,  \ 1 to 0
  1c c, 01 c, 0e c, 0f c, 39 c, 0c c, 0d c, 1a c, 1b c, 2b c, 2b c, 27 c, 28 c,  \ Enter to Caps Lock
  29 c, 33 c, 34 c, 35 c, 3a c,
  3b c, 3c c, 3d c, 3e c, 3f c, 40 c, 41 c, 42 c, 43 c, 44 c, 57 c, 58 c,  \ F1 to F12
  b7 c, 46 c, 00 c, d2 c, c7 c, c9 c, d3 c, cf c, d1 c, cd c, cb c, d0 c, c8 c,  \ Print Screen to Up
  45 c, b5 c, 37 c, 4a c, 4e c, 9c c, 4f c, 50 c, 51 c, 4b c, 4c c, 4d c, 47 c,  \ the keypad
  48 c, 49 c, 52 c, 53 c, 56 c,
decimal
here key-codes - constant known-keys  align
create modifier-codes                    \ the keys that have a bit each, in the first byte of a report
  $1d c, $2a c, $38 c, $db c, $9d c, $36 c, $b8 c, $dc c,

: send-code { key-code pressed? -- }
  key-code 0= if exit then
  key-code after-extended and if extended-code keep-key then
  key-code 127 and  pressed? 0= if released or then  keep-key ;
: >key-code ( key -- key-code | 0 ) first-key - dup known-keys u< if key-codes + c@ else drop 0 then ;

\ The driver waits for the interrupt of the older keyboard, so this counts one.
1 constant keyboard-irq
: wake-keyboard ( -- ) 1 keyboard-irq irq-state irq-arrived +! ;

\ An older keyboard repeats a key that is held. For these, a task has to do that.
500 constant repeat-delay  33 constant repeat-interval   \ milliseconds
0 value repeated-key  0 value repeat-time
$39 constant caps-lock                   \ Repeating it would turn it on and off.
: repeat-key ( -- )
  repeated-key 0= if exit then
  \ While nothing takes the codes, more would only fill the queue.
  uptime repeat-time <  kept-count 0<> or if exit then
  repeated-key >key-code true send-code  wake-keyboard  uptime repeat-interval + to repeat-time ;

\ A report has a byte with the modifiers, an unused one, and the numbers of up to six keys that are held. What has
\ changed follows from the one before.
8 constant report-size
: held? { key report -- flag } report report-size + report 2 + ?do i c@ key = if true exit then loop false ;
: change-modifiers { new old -- }
  8 0 do
    new i rshift 1 and  old i rshift 1 and  2dup <> if
      drop 0<> modifier-codes i + c@ swap send-code
    else 2drop then
  loop ;
: change-keys { new old | key -- }
  report-size 2 ?do
    old i + c@ to key
    key first-key < 0=  key new held? 0= and if
      key >key-code false send-code  key repeated-key = if 0 to repeated-key then
    then
  loop
  report-size 2 ?do
    new i + c@ to key
    key first-key < 0=  key old held? 0= and if
      key >key-code true send-code
      key caps-lock <> if key to repeated-key  uptime repeat-delay + to repeat-time then
    then
  loop ;
: use-keys { new old -- }
  new 2 + c@ 1 = if exit then            \ More keys are held than the keyboard can tell apart.
  new c@ old c@ change-modifiers  new old change-keys
  new old report-size move  wake-keyboard ;

\ ---- The mouse. Bytes for the buttons, the movement right and down, and that of the wheel, which counts up.

: signed-byte ( address -- n ) c@ dup 127 > if 256 - then ;
: use-movement { report length -- }
  length 3 < if exit then
  report 1+ signed-byte  report 2 + signed-byte  report c@ 7 and
  length 3 > if report 3 + signed-byte negate else 0 then  move-mouse ;

\ ---- Reports

2048 constant old-report                 \ The buffer of a keyboard has the one before here.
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
    length report-size < 0= if report report old-report + use-keys then
  else report length use-movement then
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
\ If a keyboard is removed while keys are held, they are released.
create no-keys report-size allot  no-keys report-size erase
: release-keys { device | endpoint -- }
  for-keyboard device find-purpose to endpoint
  endpoint 0= if exit then  endpoint ep-buffer @ 0= if exit then
  interrupts-off  no-keys endpoint ep-buffer @ old-report + use-keys  interrupts-on ;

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
  interrupts-off repeat-key interrupts-on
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
