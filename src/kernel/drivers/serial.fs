\ Input from the first serial port. serial.c starts the port and sends to it, as the kernel reports
\ problems there even without Forth.

$3f8 constant serial-data                \ the first port. The others follow it.
serial-data 1+ constant serial-interrupts
serial-data 5 + constant serial-status
kernel' serial_present c@ constant serial?

\ Terminals send 13 for Enter, and 127 for Backspace.
: from-terminal ( char -- char ) case 13 of 10 endof 127 of 8 endof dup endcase ;
: receive-serial ( -- )
  begin serial-status port-c@ 1 and while
    typed-full? if true held-back ! exit then
    serial-data port-c@ from-terminal
    \ Above 127 is what is not ASCII. The keyboard has such codes for keys with Shift.
    dup 128 < if add-typed else drop then
  repeat ;
: start-serial ( -- )
  serial? 0= if exit then
  ['] receive-serial serial-irq connect-irq
  1 serial-interrupts port-c!
  serial-irq irq-now ;                   \ what came before
start-serial
