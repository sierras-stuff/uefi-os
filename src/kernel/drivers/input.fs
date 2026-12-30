\ Typed characters, from the keyboard and the serial port alike. Enter is 10 and Backspace is 8.
\ The drivers put them in a queue, and keys.fs decides which task gets them.

256 constant typed-size
typed-size buffer: typed
variable typed-in  variable typed-out    \ count up forever
0 typed-in !  0 typed-out !
: typed-place ( n -- address ) typed-size mod typed + ;
: typed? ( -- flag ) typed-in @ typed-out @ <> ;
: typed-full? ( -- flag ) typed-in @ typed-out @ - typed-size = ;

\ Ctrl-C stops the running command, so it works even if no program reads the queue. While
\ TAKES-CTRL-C is set, it is a character like others, so that the editor can copy with it.
\ If the last one has not been read after a while, the task that should do so hangs, or the driver, and
\ this one has to stop the command.

kernel' input_interrupted constant interrupted  \ one byte. The command that stops clears it.
3 constant ctrl-c
500 constant patience                    \ in milliseconds
variable ctrl-c-time   0 ctrl-c-time !   \ since when one waits to be read, or 0
: ctrl-c-is-character? ( -- flag )
  takes-ctrl-c @ 0=  typed-full? or if false exit then
  ctrl-c-time @ 0= if uptime 1 max ctrl-c-time !  true exit then
  uptime ctrl-c-time @ - patience < ;
: press-ctrl-c ( -- character? )
  ctrl-c-is-character? dup if exit then  0 ctrl-c-time !  1 interrupted c! ;

\ These run in interrupts, or while they are off.
: put-typed ( char -- ) typed-full? if drop exit then  typed-in @ typed-place c!  1 typed-in +! ;
: add-typed ( char -- ) dup ctrl-c = if press-ctrl-c 0= if drop exit then then  put-typed ;

\ The serial port keeps characters for which there is no room.
4 constant serial-irq
variable held-back  false held-back !

: take-typed ( -- char ) \ if there is one
  alone typed-out @ typed-place c@  1 typed-out +!
  dup ctrl-c = if 0 ctrl-c-time ! then
  held-back @ if false held-back ! serial-irq irq-now then ;

run-directly
export typed? take-typed
