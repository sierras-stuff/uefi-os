\ What drivers of input devices can do from user mode, if USES-INPUT allows it. Others could otherwise type
\ commands at the prompt, which runs in the kernel.

: check-input ( -- )
  caller-server server-input @ 0= abort" this server is no driver for input" ;

\ The serial port also adds to the queue, in its interrupts. Ctrl-C has been looked at before
\ (kernel/drivers/ps2.fs), so here it is a character.
: type-key ( char -- ) undisturbed interrupts-off put-typed interrupts-on ;
: type-key-for ( char -- ) check-input type-key ;
1 0 ' type-key-for service-by type-key

: move-mouse-for ( right down buttons turned -- ) check-input move-mouse ;
4 0 ' move-mouse-for service-by move-mouse

\ The bytes that the keyboard and the mouse have sent: for each, one that says which
: take-ps2 ( -- text length ) true abort" only the driver can take these" ;
kept-size buffer: taken-bytes
: take-ps2-for ( -- address length )
  check-input  kept-count { length }
  length 0 ?do kept-out @ i + kept-place c@  taken-bytes i + c! loop
  length kept-out +!  taken-bytes length answer ;
0 2 ' take-ps2-for service-by take-ps2

export type-key take-ps2
