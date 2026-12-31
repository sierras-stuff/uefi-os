\ Input from the first serial port: the part of the driver that has to be in the kernel. The rest is a
\ server in user mode (user/drivers/serial.fs). As for the keyboard (ps2.fs), this fetches the characters
\ during the interrupt and looks for Ctrl-C. While the server does not run, it also does the rest, so that
\ there is a way to enter commands if the files in user/ could not be loaded, or if a driver fails.
\ serial.c starts the port and sends to it, as the kernel reports problems there even without Forth.

$3f8 constant serial-data                \ the first port. The others follow it.
serial-data 1+ constant serial-interrupts
serial-data 5 + constant serial-status
kernel' serial_present c@ constant serial?

256 constant received-size
received-size buffer: received
variable received-in  0 received-in !    \ count up forever. Only the interrupt writes this one,
variable received-out  0 received-out !  \ and only what takes the characters this one.
: received-count ( -- n ) received-in @ received-out @ - ;
: received-place ( n -- address ) received-size mod received + ;

\ What does not fit stays in the port, and the other computer has to wait.
: collect-serial ( -- )
  begin serial-status port-c@ 1 and while
    received-count received-size = if true held-back ! exit then
    serial-data port-c@
    \ If Ctrl-C stops a command, nobody else gets it.
    dup ctrl-c = if press-ctrl-c else true then
    if received-in @ received-place c!  1 received-in +! else drop then
  repeat ;

\ Terminals send 13 for Enter, and 127 for Backspace. Above 127 is what is not ASCII. The keyboard has
\ such codes for keys with Shift.
: from-terminal ( char -- key | 0 )
  case 13 of 10 endof 127 of 8 endof dup 127 > if 0 else dup then swap endcase ;

\ Without the server
: type-received ( -- )
  begin received-count while
    typed-full? if true held-back ! exit then
    received-out @ received-place c@ from-terminal  1 received-out +!  ?dup if put-typed then
  repeat ;
: receive-serial ( -- ) collect-serial type-received ;
: start-serial ( -- )
  serial? 0= if exit then
  ['] receive-serial serial-irq connect-irq
  1 serial-interrupts port-c!
  serial-irq irq-now ;                   \ what came before
start-serial
