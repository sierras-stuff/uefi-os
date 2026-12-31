\ Input from the serial port. This server turns what a terminal sends into keys. The kernel has set up the
\ port, and fetches the characters (kernel/drivers/serial.fs says why).

received-size buffer: serial-keys
: type-text { text length | keys -- }
  0 to keys
  text length bounds ?do i c@ from-terminal ?dup if serial-keys keys + c!  1 +to keys then loop
  serial-keys keys length type-serial ;
: run-serial ( -- )
  begin wait-interrupt drop  begin received-text dup while type-text repeat 2drop again ;

server: serial-driver run-serial
  serial-irq uses-interrupt
  ' collect-serial collects
  ' room-again? wakes-on
  uses-input

\ The kernel does all of it after the server has ended, until there is a new one.
: serial-ended ( process -- ) process-server @ serial-driver = if start-serial then ;
' serial-ended when-process-ends
: start-serial-driver ( -- ) serial? if serial-driver watch-server then ;
start-serial-driver

export serial-driver
