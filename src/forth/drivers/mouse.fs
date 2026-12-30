\ Mouse. It sends three bytes whenever it moves or a button changes: flags and buttons, horizontal
\ movement, and vertical movement. Mice with a wheel add a fourth byte for it.

\ X and y have 24 bits each, and the buttons are above them. All are in one cell, so that they
\ belong together even if the mouse moves while a word reads them.
variable mouse-state
: mouse! ( x y buttons -- ) 24 lshift or 24 lshift or mouse-state ! ;
: mouse ( -- x y buttons ) \ x and y are always on the screen
  mouse-state @  dup $ffffff and  swap 24 rshift dup $ffffff and  swap 24 rshift ;
screen-width 2/ screen-height 2/ 0 mouse!

variable wheel-turned  0 wheel-turned !
code exchange ( n address -- old ) \ in one step
  dpop rcx
  mov rax, [rbp]
  xchg [rcx], rax
  mov [rbp], rax
  ret
end-code
: mouse-wheel ( -- n ) 0 wheel-turned exchange ;         \ since the last call. Down is positive.

4 buffer: packet                         \ the bytes so far
variable packet-received  0 packet-received !
3 value packet-size
: packet-flag? ( mask -- flag ) packet c@ and 0<> ;
: movement ( n sign -- n ) \ the sign is one of the flags
  swap packet + c@  swap packet-flag? if 256 - then ;
: on-screen ( n size -- n ) 1- min 0 max ;
: use-packet ( -- )
  packet-size 4 = if packet 3 + c@ dup 127 > if 256 - then wheel-turned +! then
  mouse drop
  $c0 packet-flag? 0= if                 \ otherwise it moved further than fits
    2 $20 movement - screen-height on-screen     \ The mouse counts upwards.
    swap  1 $10 movement + screen-width on-screen  swap
  then
  packet c@ 7 and mouse! ;
: receive-mouse ( byte -- )
  \ Skip bytes until one can be the first, in case some were lost. That one has bit 3 set.
  packet-received @ 0= if dup 8 and 0= if drop exit then then
  packet packet-received @ + c!  1 packet-received +!
  packet-received @ packet-size = if 0 packet-received !  use-packet then ;

export mouse mouse-wheel
