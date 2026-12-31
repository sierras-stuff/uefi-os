\ What drivers of input devices can do from user mode, if USES-INPUT allows it. Others could otherwise type
\ commands at the prompt, which runs in the kernel.

: check-input ( -- )
  caller-server server-input @ 0= abort" this server is no driver for input" ;

\ Interrupts add to the queue, too, while the serial port has no driver. Ctrl-C has been looked at before
\ (kernel/drivers/ps2.fs and serial.fs), so here it is a character.
: type-key ( char -- ) undisturbed interrupts-off put-typed interrupts-on ;
: type-key-for ( char -- ) check-input type-key ;
1 0 ' type-key-for service-by type-key

: move-mouse-for ( right down buttons turned -- ) check-input move-mouse ;
4 0 ' move-mouse-for service-by move-mouse

\ The bytes that keyboards and mice have sent. Each is followed by its source (kernel/drivers/ps2.fs).
: take-input ( -- text length ) true abort" only the driver can take these" ;
kept-size buffer: taken-bytes
: take-input-for ( -- address length )
  check-input  kept-count { length }
  length 0 ?do kept-out @ i + kept-place c@  taken-bytes i + c! loop
  length kept-out +!  taken-bytes length answer ;
0 2 ' take-input-for service-by take-input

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

export type-key take-input received-text type-serial
