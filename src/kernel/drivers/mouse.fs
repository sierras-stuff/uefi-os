\ Where the mouse is. Its driver (libraries/input/mouse.fs) says how far it has moved.

\ X and y have 24 bits each, and the buttons are above them. All are in one cell, so that they
\ belong together even if a task switches while it reads them.
variable mouse-state
: mouse! ( x y buttons -- ) 24 lshift or 24 lshift or mouse-state ! ;
: mouse ( -- x y buttons ) \ x and y are always on the screen
  mouse-state @  dup $ffffff and  swap 24 rshift dup $ffffff and  swap 24 rshift ;
screen-width 2/ screen-height 2/ 0 mouse!

variable wheel-turned  0 wheel-turned !
: mouse-wheel ( -- n ) \ since the last call. Down is positive.
  alone wheel-turned @  0 wheel-turned ! ;

: on-screen ( n size -- n ) 1- min 0 max ;
: move-mouse ( right down buttons turned -- )
  alone { right down buttons turned }
  turned wheel-turned +!
  mouse drop  down + screen-height on-screen  swap right + screen-width on-screen  swap
  buttons 7 and mouse! ;

export mouse mouse-wheel move-mouse
