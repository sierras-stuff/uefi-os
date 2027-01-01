\ What drivers of input devices can do from user mode, if USES-INPUT allows it. Others could otherwise type
\ commands at the prompt, which runs in the kernel.

: check-input ( -- )
  caller-server server-input @ 0= abort" this server is no driver for input" ;

\ Interrupts add to the queue, too, while the serial port has no driver, and look for Ctrl-C before that
\ (kernel/drivers/serial.fs). So here it is a character.
: type-key ( char -- ) undisturbed interrupts-off put-typed interrupts-on ;
\ From a driver, Ctrl-C stops a command. It only arrives if the driver gets some time, so it cannot stop a word that lets
\ nothing else run, such as an endless loop in machine code.
: note-ctrl-c ( -- character? ) undisturbed interrupts-off press-ctrl-c interrupts-on ;
: type-key-for ( char -- )
  check-input  dup ctrl-c = if note-ctrl-c 0= if drop exit then then  type-key ;
1 0 ' type-key-for service-by type-key

: move-mouse-for ( right down buttons turned -- ) check-input move-mouse ;
4 0 ' move-mouse-for service-by move-mouse

\ The serial port. Its driver gets a copy of the characters, but only as many as there is room for in the queue
\ of keys. They are removed when it hands over the keys for them. So nothing is lost if the driver is
\ stopped at any point. Without room, both words wait, and ROOM-AGAIN? says when the driver can go on.
variable waits-for-room  false waits-for-room !
: room-again? ( -- flag ) waits-for-room @ typed-full? 0= and ;
: need-room ( n -- ) typed-room > dup waits-for-room !  if not-yet then ;

: received-text ( -- text length ) true abort" only the driver can read these" ;
received-size buffer: received-copy
: received-text-for ( -- address length )
  check-input  received-count 1 min need-room
  received-count typed-room min { length }
  length 0 ?do received-out @ i + received-place c@  received-copy i + c! loop
  received-copy length answer ;
0 2 ' received-text-for service-by received-text

\ The driver gets this right from its file (drivers.fs). The kernel does all of it after the server has ended, until there
\ is a new one.
0 value serial-server
: uses-serial-port ( -- )
  serial-irq uses-interrupt  ['] collect-serial collects  ['] room-again? wakes-on  uses-input
  last-server to serial-server ;
: serial-ended ( process -- ) process-server @ ?dup if serial-server = if start-serial then then ;
' serial-ended when-process-ends
' uses-serial-port s" use the serial port" driver-rights add-name

\ COUNT is that of the characters. Some have no key.
: use-serial ( count keys length -- ) undisturbed bounds ?do i c@ type-key loop  received-out +! ;
: type-serial ( keys length count -- ) true abort" only the driver can type these" ;
: type-serial-for { keys length count -- }
  check-input
  count 0 received-count 1+ within  length 0 count 1+ within and 0= abort" there are not that many characters"
  length need-room
  count keys length borrow use-serial
  \ There may be more in the port, for which there is room now.
  held-back @ if false held-back ! serial-irq irq-now then ;
3 0 ' type-serial-for service-by type-serial

export type-key received-text type-serial
