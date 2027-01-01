\ Input from the serial port. This server turns what a terminal sends into keys. The kernel has set up the
\ port, and fetches the characters (kernel/drivers/serial.fs says why).

default-words system-words internals driver-words internals
part serial-words

received-size buffer: serial-keys
: type-text { text length | keys -- }
  0 to keys
  text length bounds ?do i c@ from-terminal ?dup if serial-keys keys + c!  1 +to keys then loop
  serial-keys keys length type-serial ;
: run-serial ( -- )
  begin wait-interrupt drop  begin received-text dup while type-text repeat 2drop again ;

export run-serial
