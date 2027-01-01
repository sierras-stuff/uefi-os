\ ---- Pictures. A process can have a list of its own, which it fills without the kernel. That is the
\ picture of its window. The kernel copies it and checks it, and the desktop adds it to the list of its canvas.

$10000 constant picture-bytes            \ at first
$1000000 constant most-picture-bytes     \ More must be a mistake, such as an endless loop.
0 value picture-start  0 value picture-room
: new-picture ( bytes -- ) \ in the process
  dup 4096 / pages dup 0= abort" there is not enough memory"  to picture-start to picture-room
  picture-start picture-room use-list
  0 area canvas-pixels !  true canvas-in-use ! ;
: begin-picture ( -- ) picture-bytes new-picture ;
: picture-ends ( -- address address ) area list-start area list-end ;    \ where these two are
\ What does not fit is missing in this picture, and the next one has twice as much room.
: picture-full? ( -- flag ) area list-end @ area list-limit @ u< 0=  picture-room most-picture-bytes < and ;
: clear-picture ( -- )
  picture-full? 0= if clear-list exit then
  picture-start picture-room  picture-room 2* new-picture  4096 / free-pages ;

\ Texts may be anywhere, as (GLYPHS) checks each pixel. (FILL) relies on BOX for that. The numbers
\ have no sign here, so negative ones are too large.
: valid-command? { command left | size length -- flag }
  left command-bytes < if false exit then
  command command-size l@ to size  command command-length l@ to length
  size command-bytes <  size left > or  size 7 and or if false exit then
  length image-length = if
    size image-bytes <> if false exit then  0 to length  \ The rest is as for a box.
  then
  length if length command-width size > 0= exit then     \ the text and what is before it
  command command-x l@ command command-width l@ + screen-width > 0=
  command command-y l@ command command-height l@ + screen-height > 0= and ;
: valid-picture? { address length | at -- flag }
  begin at length < while
    address at + length at - valid-command? 0= if false exit then
    address at + command-size l@ +to at
  repeat true ;

\ The rectangle of a picture is that of the first box in it.
: picture-rect ( address length -- x y width height )
  0= if drop 200 200 480 120 exit then
  { first }
  first command-length l@ if 0 0 0 0 exit then
  first command-x l@  first command-y l@  first command-width l@  first command-height l@ ;

\ ---- Images. Everything before one has to be on the canvas already.

: canvas-place ( x y -- address ) screen-width * + 4 * area canvas-pixels @ + ;
: colour>pixel ( colour -- pixel ) \ as images have them
  red-first if dup 16 rshift  over $ff00 and or  swap 255 and 16 lshift or then ;
: copy-to-canvas { source row x y width height -- }
  paint-list
  height 0 ?do  source i row * +  x y i + canvas-place  width 4 * move  loop ;
: add-image { source row x y width height | new -- }
  area list-end @ to new
  new area list-limit @ u< 0= if exit then
  image-bytes new command-size l!  0 new command-pixel l!  image-length new command-length l!
  x new command-x l!  y new command-y l!  width new command-width l!  height new command-height l!
  source new image-source !  row new image-row !  image-bytes area list-end +! ;
\ ROW is the number of pixels from the beginning of one row to that of the next.
: draw-image { source row x y width height -- }
  canvas? 0= abort" an image needs a window"
  row 4 * to row
  x 0< if x 4 * negate +to source  x +to width  0 to x then
  y 0< if y negate row * +to source  y +to height  0 to y then
  screen-width x - width min to width  screen-height y - height min to height
  width 0> height 0> and 0= if exit then
  source row x y width height
  area canvas-pixels @ if copy-to-canvas else add-image then ;    \ In a process, there is only the picture.

export draw-image colour>pixel
export picture-bytes most-picture-bytes begin-picture picture-full? clear-picture picture-ends picture-rect valid-picture?
