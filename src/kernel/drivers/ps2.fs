\ PS/2 controller, which serves both the keyboard and the mouse

$60 constant ps2-data
$64 constant ps2-status                  \ and commands, for writing
 1 constant output-full  2 constant input-full  $20 constant from-mouse  \ bits of the status

\ Both devices share one data port, so either interrupt handles both.
: receive-ps2 ( -- )
  begin ps2-status port-c@ dup output-full and while
    ps2-data port-c@  swap from-mouse and if receive-mouse else receive-key then
  repeat drop ;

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

: set-up ( settings -- settings )
  %01000011 or                           \ interrupts of both, and the scan codes of the first PCs
  %00110000 invert and ;                 \ both are on
code receive-ps2-now ( -- ) \ the same as an interrupt of the keyboard, see receive-now
  int 34
  ret
end-code
: start-ps2 ( -- )
  ps2-status port-c@ $ff = if exit then  \ Nothing answers at this port.
  keyboard-off command-ps2  mouse-off command-ps2        \ Neither may send anything during setup.
  100 0 do ps2-status port-c@ output-full and if ps2-data port-c@ drop then loop
  read-settings command-ps2  answer-ps2 set-up
  write-settings command-ps2  ps2-data send-ps2
  start-mouse
  keyboard-on command-ps2  start-reporting ps2-data send-ps2  answer-ps2 drop
  ['] receive-ps2 1 connect-irq
  if ['] receive-ps2 12 connect-irq then
  receive-ps2-now ;                      \ A byte that came before does not interrupt again.
start-ps2
