\ Typed characters, from the keyboard and the serial port alike. Enter is 10 and Backspace is 8.
\ The drivers put them in a queue, and keys.fs decides which task gets them.

256 constant typed-size
typed-size buffer: typed
variable typed-in  variable typed-out    \ count up forever. Only interrupts change the first.
0 typed-in !  0 typed-out !
: typed-place ( n -- address ) typed-size mod typed + ;
: typed? ( -- flag ) typed-in @ typed-out @ <> ;
: typed-full? ( -- flag ) typed-in @ typed-out @ - typed-size = ;

\ Ctrl-C stops the running command, so it works even if no program reads the queue. While
\ TAKES-CTRL-C is set, it is a character like others, so that the editor can copy with it.
\ If the last one is still in the queue after a while, the task that should read it hangs, and this
\ one has to stop that task.

kernel' input_interrupted constant interrupted  \ one byte. The command that stops clears it.
3 constant ctrl-c
500 constant patience                    \ in milliseconds
variable ctrl-c-place  0 ctrl-c-place !  \ of the last one in the queue
variable ctrl-c-time   0 ctrl-c-time !   \ when that was
: ctrl-c-unread? ( -- flag )
  ctrl-c-place @ typed-out @ -  typed-in @ typed-out @ -  u<
  ctrl-c-place @ typed-place c@ ctrl-c = and ;
: ctrl-c-is-character? ( -- flag )
  takes-ctrl-c @ 0=  typed-full? or if false exit then
  ctrl-c-unread? if uptime ctrl-c-time @ - patience < exit then
  typed-in @ ctrl-c-place !  uptime ctrl-c-time !  true ;

\ For drivers, in interrupts
: add-typed ( char -- )
  dup ctrl-c = if ctrl-c-is-character? 0= if drop 1 interrupted c! exit then then
  typed-full? if drop exit then
  typed-in @ typed-place c!  1 typed-in +! ;

\ The serial port keeps characters for which there is no room.
4 constant serial-irq
variable held-back  false held-back !

\ Does the same as an interrupt of the device. Its number is that of the IRQ + 33 (see cpu.h).
code receive-now ( -- )
  int 37
  ret
end-code

: take-typed ( -- char ) \ if there is one
  alone typed-out @ typed-place c@  1 typed-out +!
  held-back @ if false held-back ! receive-now then ;

run-directly
export typed? take-typed
