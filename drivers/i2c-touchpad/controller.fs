\ The controller of an I2C bus. AMD uses one from Synopsys, which many other processors have, too. Each transfer writes some
\ bytes to a device, and then reads some. Both go through small queues in the controller.

0 value controller                       \ the address of its registers
\ Tests replace these two.
' l@ value read-register  ' l! value write-register
: reg@ ( offset -- n ) controller + read-register execute ;
: reg! ( n offset -- ) controller + write-register execute ;

$00 constant i2c-settings    $04 constant i2c-target      $10 constant i2c-queue
$1c constant fast-high       $20 constant fast-low        $30 constant i2c-interrupts
$34 constant i2c-events      $40 constant clear-events    $6c constant i2c-enable
$70 constant i2c-status      $7c constant i2c-hold        $80 constant failure-reason
$9c constant enabled-status  $f4 constant i2c-abilities   $fc constant i2c-kind
$44570140 constant i2c-controller        \ what the last register contains

\ Bits of the registers
$65 constant fast-master                 \ up to 400 kHz, and only the controller begins transfers
$100 constant then-read  $200 constant then-stop  $400 constant start-again      \ with a byte in the queue
$40 constant gave-up  $200 constant has-stopped                  \ events
$02 constant room-to-write  $08 constant can-be-read  $20 constant still-busy    \ status

\ ---- Turning it on

\ The firmware can have turned the power of a controller off. Two registers for each device say how it is, and change that.
$fed81e00 constant power-registers  5 constant first-power
' c@ value read-power  ' c! value write-power
: power-place ( -- address ) controller first-controller - 4096 / first-power + 2* $40 + power-registers + ;
: has-power? ( -- flag ) power-place 1+ read-power execute 3 and 3 = ;
: give-power { | start -- flag }
  has-power? if true exit then
  power-place read-power execute  $f4 and 9 or  power-place write-power execute
  uptime to start  begin has-power? if true exit then  uptime start - 50 > until false ;

0 value queue-room                       \ how many bytes fit into each queue
: stop-i2c { | start -- }
  0 i2c-enable reg!  uptime to start
  begin enabled-status reg@ 1 and 0= if exit then  uptime start - 20 > until ;
\ The clock of these controllers has 150 MHz. The numbers are for how long the line is high and low: 0.9 and 1.6 microseconds,
\ which includes the time that the voltage takes to change.
: start-i2c ( -- flag ) \ false if there is no such controller
  give-power 0= if false exit then
  i2c-kind reg@ i2c-controller <> if false exit then
  stop-i2c
  i2c-abilities reg@ dup 8 rshift 255 and swap 16 rshift 255 and min 1+ to queue-room
  132 fast-high reg!  239 fast-low reg!
  i2c-hold reg@ dup $ff0000 and 0= if $10000 or i2c-hold reg! else drop then
  0 i2c-interrupts reg!  fast-master i2c-settings reg!
  true ;

\ ---- A transfer

200 constant transfer-patience           \ milliseconds
-1 constant no-progress                  \ Other numbers are from the register, such as 1 if no device has answered.
: failure? ( -- n | 0 ) i2c-events reg@ gave-up and if failure-reason reg@ $ffff and 1 max else 0 then ;
: begin-transfer ( device -- )
  stop-i2c  i2c-target reg!  1 i2c-enable reg!  clear-events reg@ drop ;
: last-bit ( done all -- bit ) 1- = if then-stop else 0 then ;
: transfer { out out-length in in-length device | sent asked got start failure -- failure } \ 0 if it has worked
  device begin-transfer  uptime to start
  0 to sent  0 to asked  0 to got
  begin got in-length < sent out-length < or while
    failure? ?dup if to failure stop-i2c failure exit then
    uptime start - transfer-patience > if stop-i2c no-progress exit then
    i2c-status reg@ room-to-write and if
      sent out-length < if
        out sent + c@  in-length 0= if sent out-length last-bit or then  i2c-queue reg!  1 +to sent
      else asked in-length < asked got - queue-room < and if
        then-read  asked 0= out-length 0<> and if start-again or then  asked in-length last-bit or  i2c-queue reg!  1 +to asked
      then then
    then
    begin got in-length < if i2c-status reg@ can-be-read and else 0 then while
      i2c-queue reg@ in got + c!  1 +to got
    repeat
  repeat
  \ What has been written is only in the queue so far.
  begin i2c-events reg@ has-stopped gave-up or and 0= while
    uptime start - transfer-patience > if stop-i2c no-progress exit then
  repeat
  failure? stop-i2c ;
