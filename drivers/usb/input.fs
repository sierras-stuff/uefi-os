\ Reports of USB keyboards and mice: a keyboard sends which keys are held, and a mouse how far it has moved. controller.fs
\ gets them from the devices.
\
\ The numbers of keys are changed to the codes of older keyboards. So libraries/input/keyboard.fs handles both kinds.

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
6 constant c-number                      \ With Ctrl, it would stop the next commands, too.
: repeats? ( key -- flag ) dup caps-lock-number <>  swap c-number <> control @ 0= or  and ;
: repeat-key ( -- )
  repeated-key 0= if exit then  uptime repeat-time < if exit then
  repeated-key >key-code true press-code  uptime repeat-interval + to repeat-time ;

\ A report says which keys are held. What has changed follows from the one before.
\ The first byte has the modifiers, the second is unused, and the numbers of up to six keys follow.
8 constant report-size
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
      key repeats? if key to repeated-key  uptime repeat-delay + to repeat-time then
    then
  loop ;
1 constant too-many
: use-keys { new old -- }
  new 2 + c@ too-many = if exit then     \ More keys are held than the keyboard can tell apart.
  new old change-modifiers  new old change-keys  new old report-size move ;
\ If a keyboard is removed while keys are held, they are released. An empty report says so.
create no-keys report-size allot  no-keys report-size erase
: release-all ( old -- ) no-keys swap use-keys ;

\ ---- The mouse

: signed-byte ( address -- n ) c@ dup 127 > if 256 - then ;
\ Bytes for the buttons, the movement right and down, and that of the wheel, which some mice do not have
4 constant movement-size
movement-size buffer: moved
: use-movement { report length -- } \ The wheel counts up.
  length 3 < if exit then
  moved movement-size erase  report moved length movement-size min move
  moved 1+ signed-byte  moved 2 + signed-byte  moved c@ 7 and  moved 3 + signed-byte negate  move-mouse ;
