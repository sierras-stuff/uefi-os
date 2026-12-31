\ The controller for the keyboard and the mouse. This server sets it up, and turns what the two send into
\ characters and movements. The kernel fetches the bytes (kernel/drivers/ps2.fs says why).

\ The controller is slow, and the devices are slower. These wait, but not forever.
250 constant answer-patience             \ milliseconds
: send-ps2 { byte port | end -- }
  uptime answer-patience + to end
  begin ps2-status port-c@ input-full and  uptime end < and while repeat  byte port port-c! ;
: command-ps2 ( command -- ) ps2-status send-ps2 ;
\ The source is FROM-MOUSE, or 0 for the keyboard and the controller. What the other one sends is skipped.
: answer-ps2 { source patience | end status byte -- byte | -1 }
  uptime patience + to end
  begin
    ps2-status port-c@ to status
    status output-full and if
      ps2-data port-c@ to byte
      status from-mouse and source = if byte exit then
    then
  uptime end > until  -1 ;
\ Bytes that were on their way can still come for a moment.
10 constant quiet-time  30 constant max-skipped
: skip-bytes ( -- )
  max-skipped 0 do
    0 quiet-time answer-ps2  from-mouse quiet-time answer-ps2  and -1 = if leave then
  loop ;

\ Commands of the controller
$20 constant read-settings  $60 constant write-settings  $d4 constant to-mouse
$a7 constant mouse-off      $a8 constant mouse-on
$ad constant keyboard-off   $ae constant keyboard-on
\ Commands of the devices, which answer each with $FA, or with $FE to get it again
$f2 constant get-type         $f3 constant set-rate      $f4 constant start-reporting
$f5 constant stop-reporting   $f6 constant use-defaults  $ff constant reset-device
$fa constant acknowledged     $fe constant send-again    $aa constant reset-done

\ A device that is moved or typed on may send other bytes before its answer.
: acknowledged? { source | end byte -- flag }
  uptime answer-patience + to end
  begin
    source answer-patience answer-ps2 to byte
    byte acknowledged = if true exit then
  byte send-again =  uptime end > or until  false ;
: command-mouse { byte -- flag }
  3 0 do
    to-mouse command-ps2  byte ps2-data send-ps2
    from-mouse acknowledged? if true exit then
  loop  false ;

\ A mouse with a wheel acts as if it had none until it gets this sequence of sample rates. Then it
\ reports a different type. The type decides, as the mouse may have understood what it did not answer.
: sample-rate ( n -- ) set-rate command-mouse drop  command-mouse drop ;
: enable-wheel ( -- )
  200 sample-rate  100 sample-rate  80 sample-rate
  get-type command-mouse if from-mouse answer-patience answer-ps2 3 = if 4 to packet-size then then ;

\ The firmware may have used the mouse and left it reporting. The answers are only certain after it has stopped.
1000 constant reset-patience
: reset-mouse ( -- flag )
  reset-device command-mouse if from-mouse reset-patience answer-ps2 reset-done = else false then
  skip-bytes ;
: prepare-mouse ( -- flag )
  stop-reporting command-mouse drop  skip-bytes
  use-defaults command-mouse  dup 0= if drop reset-mouse then ;
\ Even a mouse that did not answer is told to report. Nothing else would make it work.
: start-mouse ( -- )
  mouse-on command-ps2
  prepare-mouse if enable-wheel then  start-reporting command-mouse drop ;
: start-keyboard ( -- )
  keyboard-on command-ps2  start-reporting ps2-data send-ps2  0 acknowledged? drop
  keyboard-off command-ps2 ;

%00000011 constant interrupts-of-both
%00110000 constant both-off
%01000000 constant first-codes           \ the scan codes of the first PCs

\ Only one device is on at a time until both are ready. The mouse comes last: what it sends after its last answer is
\ the start of a message, and stays in the controller until the kernel fetches it.
: write-ps2 ( settings -- ) write-settings command-ps2  ps2-data send-ps2 ;
: read-ps2 ( -- settings )
  read-settings command-ps2  0 answer-patience answer-ps2  dup 0< if drop 0 then ;
: start-ps2 ( -- )
  ps2-status port-c@ $ff = if exit then                  \ Nothing answers at this port.
  keyboard-off command-ps2  mouse-off command-ps2  skip-bytes
  read-ps2  first-codes or  [ both-off interrupts-of-both or ] literal invert and { settings }
  settings both-off or write-ps2
  start-keyboard  start-mouse
  settings interrupts-of-both or write-ps2 ;

: use-byte ( address -- bytes ) \ how many it has used
  dup 1+ c@ { source }
  source usb-mouse =  source usb-keyboards - max-devices u<  or if source use-report-from exit then
  c@ source if receive-mouse else receive-key then  2 ;
: use-bytes ( text length -- ) bounds ?do i use-byte +loop ;
\ Without such a controller, there are still the reports of USB devices (usb-input.fs).
: wait-for-input ( -- ) repeated-key if repeat-time wait-interrupt-until else wait-interrupt then drop ;
: run-ps2 ( -- )
  start-ps2  begin wait-for-input  take-input use-bytes  repeat-key again ;

server: ps2-driver run-ps2
  ps2-data 1 uses-ports  ps2-status 1 uses-ports
  1 uses-interrupt  12 uses-interrupt
  ' collect-ps2 collects
  uses-input
ps2-driver watch-server

export ps2-driver
