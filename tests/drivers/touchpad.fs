\ The driver of touchpads on an I2C bus. QEMU has neither the bus nor a touchpad, so words of this file act as both: they
\ answer when the driver uses the registers of the controller.
new
include libraries/hid/hid.fs
include libraries/touchpad/main.fs
include drivers/i2c-touchpad/main.fs
default-words
system-words internals driver-words internals hid-words internals touchpad-words internals i2c-touchpad-words internals

\ Bytes in hexadecimal, up to the end of the line, and those for a finger
: bytes, ( "bytes" -- ) 10 parse begin next-name dup while hex text>n decimal drop c, repeat 2drop 2drop ;

: finger, s" bytes, 09 22 a1 02 15 00 25 01 09 47 09 42 95 02 75 01 81 02 95 01 75 03 25 05 09 51 81 02" evaluate ;
: place, s" bytes, 75 01 95 03 81 03 05 01 15 00 26 b0 04 75 10 95 01 09 30 81 02 26 58 02 09 31 81 02 05 0d c0" evaluate ;

\ ---- What the touchpad says about itself: three fingers in a report, a mouse, and a setting for which of both it is
create descriptor-start
bytes, 05 01 09 02 a1 01 85 02 09 01 a1 00 05 09 19 01 29 02 15 00 25 01 75 01 95 02 81 02 95 06 81 03
bytes, 05 01 09 30 09 31 15 81 25 7f 75 08 95 02 81 06 c0 c0
bytes, 05 0d 09 05 a1 01 85 01
finger, place, finger, place, finger, place,
bytes, 27 ff ff 00 00 75 10 95 01 09 56 81 02 09 54 25 7f 75 08 81 02
bytes, 05 09 09 01 25 01 75 01 95 01 81 02 95 07 81 03 c0
bytes, 05 0d 09 0e a1 01 85 04 09 22 a1 02 09 52 15 00 25 0a 75 08 95 01 b1 02 c0 c0
here descriptor-start - constant descriptor-size
align

descriptor-start descriptor-size parse-reports
T{ find-touchpad slot-count pad-wide pad-high numbered-reports? -> true 3 1200 600 true }T
T{ mode-field field-report @  count-field field-start @  pad-button field-start @ -> 4 136 144 }T
T{ make-mode-report swap c@ -> 4 1 3 }T
T{ input-field 1 bytes-of-report input-field 2 bytes-of-report -> 19 3 }T
\ The mouse has numbers with signs, and its two buttons come from a range of usages.
create mouse-report  bytes, 02 fb 05
align
T{ desktop-page $30 mouse-field mouse-report 3 field-value  desktop-page $31 mouse-field mouse-report 3 field-value -> -5 5 }T
T{ button-page 2 mouse-field mouse-report 3 field-value  button-page 3 mouse-field -> 1 0 }T
\ A part that did not arrive is 0. Descriptors that end too early or contain nonsense do no harm.
T{ desktop-page $31 mouse-field mouse-report 2 field-value -> 0 }T
: parse-all-lengths descriptor-size 0 do descriptor-start i parse-reports find-touchpad drop loop ;
T{ parse-all-lengths -> }T
create too-large  bytes, 75 20 97 ff ff ff 7f 81 02
align
too-large 9 parse-reports
\ expect: error: the descriptor of an input device is wrong
create unbalanced  bytes, c0 c0 b4 b4 b4 09 01 75 08 95 01 81 02 fe 03 00 01 02 03 19 05 29 01 81 02 05
align
T{ unbalanced 26 parse-reports field-count -> 2 }T
T{ 1 0 nth-field field-page ! 0 nth-field field-usage @ -> 1 }T

\ ---- Fingers
descriptor-start descriptor-size parse-reports find-touchpad drop
20 buffer: touch  0 value touching  0 value now  false value pressing
: no-fingers touch 20 erase 0 to touching ;
: finger { number x y | place -- }
  touching 5 * touch + to place  1 +to touching
  number 2 lshift 3 or place c!  x place 1+ put16  y place 3 + put16 ;
: report-touch ( -- ) \ 10 milliseconds after the last one
  10 +to now  touching touch 17 + c!  pressing 1 and touch 18 + c!  1 touch 19 now use-report  no-fingers ;
: let-go ( -- ) no-fingers report-touch ;
: lift ( -- ) let-go  now 60 + end-tap ;  \ and the end of a click, if this was one
: buttons-now ( -- n ) mouse nip nip ;
: start-at ( x y -- ) 0 mouse!  mouse-wheel drop  0 to rest-right 0 to rest-down 0 to rest-turn ;
100 to pointer-percent  0 to right-rest  0 to down-rest  1 to wheel-factor
mouse 24 lshift or 24 lshift or constant old-mouse

\ A slow finger: 1200 parts of the pad are 900 pixels. The first touch moves nothing.
: slow-move 100 100 start-at  9 0 do 1 500 i 2* + 300 i - finger report-touch loop mouse lift ;
T{ slow-move -> 112 94 0 }T
\ Parts of a pixel are not lost, and a fast finger goes further.
: one-by-one 100 100 start-at  9 0 do 1 500 i + 300 finger report-touch loop mouse 2drop lift ;
T{ one-by-one -> 106 }T
: fast-move 100 100 start-at  3 0 do 1 500 i 100 * + 300 finger report-touch loop mouse 2drop lift ;
T{ fast-move 100 - 400 > -> true }T
\ Another finger that touches or leaves does not make the pointer jump.
: changing 100 100 start-at  1 500 300 finger report-touch  1 500 300 finger 2 900 100 finger report-touch
  2 900 100 finger report-touch  mouse lift ;
T{ changing mouse-wheel -> 100 100 0 0 }T
\ Two fingers turn the wheel, and leave the pointer alone.
: scroll 100 100 start-at  11 0 do 1 500 100 i 24 * + finger 2 700 100 i 24 * + finger report-touch loop lift ;
T{ scroll mouse mouse-wheel -> 100 100 0 5 }T

\ A short touch is a click, which lasts for a moment.
: tap { n -- } 100 100 start-at n 0 do i 1+ 300 i 100 * + 300 finger loop report-touch let-go ;
T{ 1 tap buttons-now now 20 + end-tap buttons-now now 60 + end-tap buttons-now tapping? -> 1 1 0 false }T
T{ 2 tap buttons-now now 60 + end-tap 3 tap buttons-now now 60 + end-tap buttons-now -> 2 4 0 }T
\ A long one is none, and neither is one with a movement.
: long-touch 30 0 do 1 500 300 finger report-touch loop let-go ;
T{ long-touch buttons-now slow-move 2drop drop 1 tap now 60 + end-tap buttons-now -> 0 0 }T
: short-move 3 0 do 1 500 i 50 * + 300 finger report-touch loop let-go ;
T{ short-move buttons-now -> 0 }T
\ A palm is ignored: it is the lowest bit that says whether the touch is meant.
: palm 1 500 300 finger touch c@ 1 invert and touch c! report-touch let-go ;
T{ palm buttons-now -> 0 }T

\ Pressing the pad holds the button. Where the finger is decides which. Another one can move the pointer.
: press-at ( x y -- buttons ) true to pressing 1 -rot finger report-touch buttons-now false to pressing let-go ;
T{ 300 300 press-at buttons-now 1000 560 press-at buttons-now 300 560 press-at buttons-now -> 1 0 2 0 1 0 }T
: press-two true to pressing 1 300 300 finger 2 500 300 finger report-touch buttons-now false to pressing let-go ;
T{ press-two buttons-now tapping? -> 2 0 false }T
: drag 100 100 start-at true to pressing
  1 300 500 finger report-touch  1 300 500 finger 2 500 300 finger report-touch  1 300 500 finger 2 504 300 finger report-touch
  mouse false to pressing let-go ;
T{ drag buttons-now mouse-wheel -> 103 100 1 0 0 }T
\ The same finger can keep its number in a later touch somewhere else.
: again-elsewhere 100 100 start-at 1 200 200 finger report-touch  1000 +to now  1 900 400 finger report-touch mouse 2drop lift ;
T{ again-elsewhere -> 100 }T

\ Fingers in several reports count together: the second one says that there are 0.
5 to slot-count  slot-count 3 - to slot-count
: two-reports 100 100 start-at
  1 300 300 finger 2 400 300 finger 3 to touching report-touch
  3 500 300 finger 0 to touching report-touch  fingers let-go ;
T{ two-reports buttons-now now 60 + end-tap -> 3 4 }T
3 to slot-count
\ As long as the touchpad acts as a mouse, its reports are used, too.
T{ 100 100 start-at 2 mouse-report 3 0 use-report mouse -> 95 105 2 }T
T{ forget-fingers buttons-now -> 0 }T

\ ---- The controller and the touchpad. What the driver writes into the queue is carried out at once.

200 buffer: pad-registers                \ what the driver has written
300 buffer: received  0 value received-count       \ by the touchpad, since the start of the transfer
300 buffer: replying  0 value reply-length  0 value reply-read
16 buffer: waiting-bytes  0 value waiting-first  0 value waiting-count      \ in the queue for reading
0 value events  0 value refusal
0 value next-report                      \ 0 for none, 1 for that after the reset, and 2 for the touch
0 value fingers-on  0 value has-reset  true value has-pin  true value is-there
create own-description
bytes, 1e 00 00 01 00 00 21 00 24 00 20 00 25 00 11 00 22 00 23 00 cb 06 7f ce 00 00 00 00 00 00
align
: reply-with ( text length -- ) dup to reply-length replying swap move  0 to reply-read ;
: answer-register ( -- ) \ The driver has written the number of a register, and now it reads.
  received small16 case
    $20 of descriptor-size own-description 4 + put16  own-description 30 reply-with endof
    $21 of descriptor-start descriptor-size reply-with endof
    0 to reply-length
  endcase ;
: answer-report ( -- )
  replying 300 erase  32 to reply-length  0 to reply-read
  next-report 2 = if 21 replying put16  1 replying 2 + c!  touch replying 3 + 19 move no-fingers then
  0 to next-report ;
: take-command ( -- ) \ in the register for commands
  received small16 $22 <> if exit then
  received 3 + c@ case
    1 of true to has-reset  1 to next-report endof
    3 of received 2 + c@ $34 =  received 4 + small16 $23 = and  received 6 + small16 4 = and  received 8 + c@ 4 = and
      if received 9 + c@ to fingers-on then endof
  endcase ;
: end-transfer ( -- ) events $200 or to events  reply-length 0= received-count 2 > and if take-command then ;
: queue-read ( n -- )
  drop waiting-count queue-room = if -1 to refusal then  \ The driver must not ask for more than fits.
  reply-read reply-length < if replying reply-read + c@ else 0 then  waiting-first waiting-count + 15 and waiting-bytes + c!
  1 +to waiting-count  1 +to reply-read ;
: queue-byte { n -- }
  is-there 0= pad-registers i2c-target + l@ $2c <> or if $40 to events 1 to refusal exit then
  n then-read and if
    reply-length 0= if received-count if answer-register else answer-report then then  n queue-read
  else n received received-count + c!  1 +to received-count then
  n then-stop and if end-transfer then ;
: act-read { place | offset -- n }
  place controller - to offset
  offset case
    i2c-kind of i2c-controller endof
    i2c-abilities of $0f0f00 endof
    i2c-events of events endof
    failure-reason of refusal endof
    clear-events of 0 to events 0 to refusal 0 endof
    enabled-status of pad-registers i2c-enable + l@ endof
    i2c-status of room-to-write waiting-count if can-be-read or then endof
    i2c-queue of waiting-first waiting-bytes + c@  waiting-first 1+ 15 and to waiting-first  -1 +to waiting-count endof
    >r pad-registers offset + l@ r>
  endcase ;
: act-write { n place | offset -- }
  place controller - to offset
  offset i2c-queue = if n queue-byte exit then
  n pad-registers offset + l!
  offset i2c-enable = n 0<> and if
    0 to received-count  0 to reply-length  0 to waiting-first  0 to waiting-count
  then ;
0 value power-state  0 value power-place-used
: act-read-power ( place -- n ) dup to power-place-used  1 and if power-state else $80 then ;
: act-write-power ( n place -- ) drop $89 = if 3 to power-state then ;
: act-read-pin ( place -- n ) drop  has-pin next-report 0<> and if 0 else $10000 then ;
' act-read to read-register  ' act-write to write-register  ' act-read-pin to read-pin
' act-read-power to read-power  ' act-write-power to write-power
30 to reset-patience

: prepare-search ( pin address bus -- ) \ as if the firmware had named these
  1 to pad-count  0 nth-pad pad-bus !  0 nth-pad pad-address !  0 nth-pad pad-pin !
  0 to has-reset  0 to fingers-on  0 to power-state  0 to next-report ;
s" I2CD" drop l@ constant fourth-bus
: try-first ( -- found? ) 0 nth-pad try-candidate ;
T{ 8 $2c fourth-bus prepare-search try-first controller power-state has-reset fingers-on pin -> true $fedc5000 3 true 3 8 }T
T{ power-place-used  maker model -> $fed81e51 $06cb $ce7f }T
\ A wrong address or an unknown bus does not matter, as the driver then tries others.
T{ 8 $44 0 prepare-search try-first controller pad -> true $fedc2000 $2c }T
\ A wrong pin is noticed, and the driver then asks without one.
T{ 300 $2c fourth-bus prepare-search try-first pin -> true -1 }T
false to has-pin
T{ 8 $2c fourth-bus prepare-search try-first pin -> true -1 }T
: read-touch no-fingers 1 500 300 finger 1 touch 17 + c!  2 to next-report use-reports fingers  0 to last-failure ;
T{ read-touch -> true 1 }T
true to has-pin
T{ 8 $2c fourth-bus prepare-search try-first pin -> true 8 }T
\ A report comes all the way, and without one, the bus stays quiet.
T{ 2000 to last-time forget-fingers read-touch -> true 1 }T
T{ use-reports last-failure -> false 0 }T
\ Nothing at the address, and no controller at all
false to is-there
T{ 8 $2c fourth-bus prepare-search try-first failures -> false 0 }T
true to is-there
T{ 0 to notes-length true note-result notes notes-length + 1- c@ notes-length 40 > -> 10 true }T

\ ---- The programs of the firmware. These are two controllers, and a touchpad inside of the second one.
create program-start
bytes, 08 41 42 43 44 00 5b 82 2b 49 32 43 41 08 5f 48 49 44 0d 41 4d 44 49 30 30 31 30 00
bytes, 11 11 0a 0e 86 09 00 01 00 20 dc fe 00 10 00 00 79 00 00 00
bytes, 5b 82 4f 08 5c 2e 5f 53 42 5f 54 50 42 55 08 5f 48 49 44 0d 41 4d 44 49 30 30 31 30 00 86 09 00 01 00 50 dc fe 00 10 00 00
bytes, 5b 82 42 06 54 50 41 44 08 5f 43 49 44 0c 41 d0 0c 50
bytes, 8e 19 00 01 00 01 02 00 00 01 06 00 80 1a 06 00 2c 00 5c 5f 53 42 2e 54 50 42 55 00
bytes, 8c 25 00 01 00 01 00 13 00 00 00 00 00 00 17 00 00 19 00 28 00 00 00 08 00 5c 5f 53 42 2e 47 50 49 4f 00 00 00 00 00 00
bytes, 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
here program-start - constant program-size
align
: search-own 0 to bus-count 0 to pad-count program-start program-size search-program ;
: as-name ( text length -- n ) drop l@ ;
T{ search-own bus-count pad-count -> 2 1 }T
T{ 0 nth-pad pad-address @ 0 nth-pad pad-pin @ 0 nth-pad pad-bus @ s" TPBU" as-name = -> $2c 8 true }T
T{ s" I2CA" as-name bus-named  s" TPBU" as-name bus-named -> $fedc2000 $fedc5000 }T
T{ s" I2CC" as-name bus-named  s" XYZW" as-name bus-named -> $fedc4000 0 }T
\ The programs of QEMU name a clock, which has a packed name. The driver does not start here, as the controller is missing.
T{ s" PNP0B00" acpi-device? s" PNP0C50" acpi-device? s" AMDI0010" acpi-device? -> true false false }T
T{ 0 acpi-program nip 1000 > 999 acpi-program nip -> true 0 }T
: from-a-process 0 acpi-program 2dup s" PNP0B00" find-device-name 0<> -rot nip 999 acpi-program nip ;
T{ 0 3 ' from-a-process process in-process swap 1000 > swap -> true true 0 }T
touchpad
\ expect: There is no touchpad that has a driver.
