\ Reports of USB keyboards and mice. The kernel keeps them in the queue of the older devices
\ (kernel/drivers/usb-input.fs), and the driver in ps2.fs takes them from there.
\
\ The numbers of keys are changed to the codes of older keyboards. So keyboard.fs handles both kinds, and Shift on
\ one keyboard also counts for another.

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

: press-code { key-code pressed? -- }
  key-code 0= if exit then
  key-code after-extended and if extended-code receive-key then
  key-code 127 and  pressed? 0= if released or then  receive-key ;
: >key-code ( key -- key-code | 0 ) first-key - dup known-keys u< if key-codes + c@ else drop 0 then ;

\ An older keyboard repeats a key that is held. For these, the driver has to do that.
500 constant repeat-delay  33 constant repeat-interval   \ milliseconds
0 value repeated-key  0 value repeat-time
$39 constant caps-lock-number            \ Repeating it would turn it on and off.
: repeat-key ( -- )
  repeated-key 0= if exit then  uptime repeat-time < if exit then
  repeated-key >key-code true press-code  uptime repeat-interval + to repeat-time ;

\ A report says which keys are held. What has changed follows from the one before.
max-inputs report-size * buffer: held-keys
held-keys max-inputs report-size * erase
: held-before ( keyboard -- report ) report-size * held-keys + ;
: held? { key report -- flag } report report-size + report 2 + ?do i c@ key = if true exit then loop false ;
: change-modifiers { new old -- }
  8 0 do
    new c@ i rshift 1 and  old c@ i rshift 1 and  2dup <> if
      drop 0<> modifier-codes i + c@ swap press-code
    else 2drop then
  loop ;
: change-keys { new old | key -- }
  report-size 2 ?do
    old i + c@ to key
    key first-key < 0=  key new held? 0= and if
      key >key-code false press-code  key repeated-key = if 0 to repeated-key then
    then
  loop
  report-size 2 ?do
    new i + c@ to key
    key first-key < 0=  key old held? 0= and if
      key >key-code true press-code
      key caps-lock-number <> if key to repeated-key  uptime repeat-delay + to repeat-time then
    then
  loop ;
: use-keys { new old -- }
  new old change-modifiers  new old change-keys  new old report-size move ;

\ ---- The mouse

: signed-byte ( address -- n ) c@ dup 127 > if 256 - then ;
: use-movement { report -- } \ The wheel counts up.
  report 1+ signed-byte  report 2 + signed-byte  report c@ 7 and  report 3 + signed-byte negate  move-mouse ;

\ ---- What the queue has: each byte is followed by its source

report-size buffer: usb-report
: gather ( address length -- ) 0 ?do dup i 2* + c@ usb-report i + c! loop drop ;
: use-report-from { address source -- bytes }
  source usb-mouse = if
    address movement-size gather  usb-report use-movement  movement-size 2* exit
  then
  address report-size gather  usb-report source usb-keyboards - held-before use-keys  report-size 2* ;
