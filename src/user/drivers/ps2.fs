\ The controller for the keyboard and the mouse. This server sets it up, and turns what the two send into
\ characters and movements. The kernel fetches the bytes (kernel/drivers/ps2.fs says why).

\ The controller is slow. These wait, but not forever.
100000 constant max-tries
: send-ps2 ( byte port -- )
  max-tries 0 do ps2-status port-c@ input-full and 0= if leave then loop  port-c! ;
: command-ps2 ( command -- ) ps2-status send-ps2 ;
: answer-ps2 ( -- byte )
  max-tries 0 do ps2-status port-c@ output-full and if leave then loop  ps2-data port-c@ ;

\ Commands of the controller
$20 constant read-settings  $60 constant write-settings  $d4 constant to-mouse
$a7 constant mouse-off      $a8 constant mouse-on
$ad constant keyboard-off   $ae constant keyboard-on
\ Commands of the devices, which answer each with $FA
$f2 constant get-type         $f3 constant set-rate
$f4 constant start-reporting  $f6 constant use-defaults  $fa constant acknowledged

: command-mouse ( byte -- flag )
  to-mouse command-ps2  ps2-data send-ps2  answer-ps2 acknowledged = ;

\ A mouse with a wheel acts as if it had none until it gets this sequence of sample rates. Then it
\ reports a different type.
: sample-rate ( n -- flag ) set-rate command-mouse if command-mouse else drop false then ;
: enable-wheel ( -- )
  200 sample-rate if 100 sample-rate if 80 sample-rate if
    get-type command-mouse if answer-ps2 3 = if 4 to packet-size then then
  then then then ;
: start-mouse ( -- flag )
  mouse-on command-ps2
  use-defaults command-mouse dup if drop enable-wheel start-reporting command-mouse then ;

%00000011 constant interrupts-of-both
%00110000 constant both-off
%01000000 constant first-codes           \ the scan codes of the first PCs

\ While the controller is set up, the interrupts are off, as the kernel would take the answers.
: write-ps2 ( settings -- ) write-settings command-ps2  ps2-data send-ps2 ;
: start-ps2 ( -- flag )
  ps2-status port-c@ $ff = if false exit then            \ Nothing answers at this port.
  keyboard-off command-ps2  mouse-off command-ps2        \ Neither may send anything now.
  100 0 do ps2-status port-c@ output-full and if ps2-data port-c@ drop then loop
  read-settings command-ps2  answer-ps2  first-codes or
  [ both-off interrupts-of-both or ] literal invert and
  dup write-ps2  start-mouse drop
  keyboard-on command-ps2  start-reporting ps2-data send-ps2  answer-ps2 drop
  interrupts-of-both or write-ps2  true ;

: use-bytes ( text length -- )
  bounds ?do i c@  i 1+ c@ if receive-mouse else receive-key then 2 +loop ;
\ Without such a controller, there are still the codes from USB keyboards (kernel/drivers/usb-input.fs).
: run-ps2 ( -- )
  start-ps2 drop  begin wait-interrupt drop  take-ps2 use-bytes again ;

server: ps2-driver run-ps2
  ps2-data 1 uses-ports  ps2-status 1 uses-ports
  1 uses-interrupt  12 uses-interrupt
  ' collect-ps2 collects
  uses-input
ps2-driver watch-server

export ps2-driver
