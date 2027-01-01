\ The current rectangle, where the mouse is, and simple shapes. Widgets and windows are made of these.

16 constant char-size
: text-width ( length -- pixels ) char-size * ;
20 constant line-height                  \ of texts with several lines

\ The rectangle that drawing and mouse words work on, in screen coordinates

0 value rx  0 value ry  0 value rw  0 value rh
: rect!   ( x y width height -- ) to rh to rw to ry to rx ;
: rect    ( -- x y width height ) rx ry rw rh ;
: inside? ( x y -- flag ) ry - rh u< swap rx - rw u< and ;

\ Relative to the origin
: place   ( x y width height -- ) rect!  origin-x +to rx  origin-y +to ry ;

: frame   ( colour x y width height -- ) \ an outline
  alone rect!
  dup rx ry rw 1 box
  dup rx ry rh + 1- rw 1 box
  dup rx ry 1 rh box
  rx rw + 1- ry 1 rh box ;

0 value line-x  0 value line-y           \ where it starts
0 value line-dx  0 value line-dy         \ how far it goes
0 value line-steps
: line-pixels ( colour -- colour )
  line-steps 1+ 0 do
    dup  line-dx i * line-steps / line-x +  line-dy i * line-steps / line-y +  pixel
  loop ;
: line    ( colour x1 y1 x2 y2 -- )
  alone 2swap to line-y to line-x
  line-y - to line-dy  line-x - to line-dx
  line-dx abs line-dy abs max 1 max to line-steps
  ['] line-pixels draw-together drop ;

\ Questions about the current rectangle

: hover?   ( -- flag )
  mouse-x mouse-y inside? current-window top-window = and ;
: grabbed? ( -- flag )
  press-x press-y inside? current-window press-window = and ;
: held?    ( -- flag ) mouse-down grabbed? and ;
: clicked? ( -- flag ) mouse-released grabbed? and hover? and ;

\ How far the wheel was turned, if that is meant for the window being drawn
: wheel-here ( -- n ) current-window top-window = if wheel else 0 then ;

export frame line
