\ Changing how much everything is enlarged, while the system runs.

\ A picture for the larger screen could go over the edges of the smaller one.
: forget-pictures ( -- )
  ['] nth-host room-of 0 do i nth-host  0 over host-length !  true swap host-outdated ! loop ;
: follow-scale ( n -- )
  alone { scale | before x y buttons }
  graphics-driver 0= abort" there is no screen with a driver"
  scale scale-fits? 0= abort" that scale does not fit the screen"
  scale screen-scale = if exit then
  screen-scale to before  mouse to buttons to y to x
  scale change-scale  forget-pictures
  \ The pointer stays where it is on the glass.
  x before scale */ screen-width 1- min  y before scale */ screen-height 1- min  buttons mouse!
  2 to frames-due ;
: set-scale ( n -- ) ['] follow-scale between-frames ;

export set-scale
