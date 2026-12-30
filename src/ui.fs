\ Graphical user interface.
\
\ A program is a word that draws its whole interface with the words below. RUN-UI
\ calls it again and again. Nothing remembers the buttons between calls: BUTTON
\ draws one and returns true if it was just clicked. See UI-DEMO at the end.

\ Colours

$20303c value desktop-colour
$e4e4e0 value window-colour
$3c6e9c value title-colour
$ffffff value title-text-colour
$202020 value text-colour
$707070 value edge-colour
$ffffff value field-colour
$cfcfca value button-colour
$dfe9f2 value hover-colour
$9fb8cc value pressed-colour
$3c6e9c value accent-colour

16 constant char-size
: text-width ( length -- pixels ) char-size * ;

\ The rectangle that drawing and mouse words work on, in screen coordinates

0 value rx  0 value ry  0 value rw  0 value rh
: rect!   ( x y width height -- ) to rh to rw to ry to rx ;
: rect    ( -- x y width height ) rx ry rw rh ;
: inside? ( x y -- flag ) ry - rh u< swap rx - rw u< and ;

\ Widgets are placed relative to the origin, which WINDOW moves.

0 value origin-x  0 value origin-y
: place   ( x y width height -- ) rect!  origin-x +to rx  origin-y +to ry ;

: frame   ( colour x y width height -- ) \ an outline
  rect!
  dup rx ry rw 1 box
  dup rx ry rh + 1- rw 1 box
  dup rx ry 1 rh box
  rx rw + 1- ry 1 rh box ;

variable line-x  variable line-y
: line    ( colour x1 y1 x2 y2 -- )
  2swap line-y ! line-x !
  line-y @ - swap line-x @ - swap        \ colour dx dy
  2dup abs swap abs max                  \ colour dx dy steps
  1 max
  dup 1+ 0 do                            \ colour dx dy steps
    3 pick
    3 pick i * 2 pick / line-x @ +
    3 pick i * 3 pick / line-y @ +
    pixel
  loop 2drop 2drop ;

\ The mouse. PRESS-X and PRESS-Y are where the button last went down.

0 value mouse-x  0 value mouse-y
0 value press-x  0 value press-y
false value mouse-down                   \ held down now
false value mouse-pressed                \ went down since the last frame
false value mouse-released               \ came up since the last frame

: read-mouse ( -- changed? )
  mouse 1 and 0<>
  dup mouse-down 0= and to mouse-pressed
  dup 0= mouse-down and to mouse-released
  to mouse-down
  2dup mouse-y <> swap mouse-x <> or >r
  to mouse-y to mouse-x
  mouse-pressed if mouse-x to press-x mouse-y to press-y then
  r> mouse-pressed or mouse-released or ;

\ Questions about the current rectangle

: hover?   ( -- flag ) mouse-x mouse-y inside? ;
: grabbed? ( -- flag ) press-x press-y inside? ;
: held?    ( -- flag ) mouse-down grabbed? and ;
: clicked? ( -- flag ) mouse-released grabbed? and hover? and ;

\ Running an interface. UI-KEY is the key typed since the last frame, or 0.

false value ui-running
0 value ui-word
0 value ui-key
0 value frames-due
0 value last-frame

: close-ui ( -- ) false to ui-running ;

: draw-ui ( -- )
  0 to origin-x 0 to origin-y
  desktop-colour 0 0 screen-width screen-height box
  ui-word execute show ;

\ Draws after every input, once more to show what the input changed, and ten
\ times a second for interfaces that change by themselves. Esc closes it.
: run-ui ( xt -- )
  to ui-word
  true canvas true to ui-running false to mouse-down 1 to frames-due
  begin ui-running while
    key? if key else 0 then to ui-key
    read-mouse ui-key or if 2 to frames-due then
    uptime last-frame - 100 >= if frames-due 1 max to frames-due then
    frames-due if
      -1 +to frames-due uptime to last-frame draw-ui
    else 1 ms then
    ui-key 27 = if close-ui then
  repeat
  false canvas page ;

\ Widgets. Positions are relative to the window they are in.

: label ( text length x y -- )
  origin-y + swap origin-x + swap text-colour -rot draw-text ;

: centred ( text length colour -- ) \ draws in the middle of the rectangle
  over text-width rw swap - 2/ rx +
  rh char-size - 2/ ry + draw-text ;

: button ( text length x y width height -- clicked? )
  place
  held? hover? and if pressed-colour else
  hover? if hover-colour else button-colour then then rect box
  edge-colour rect frame
  text-colour centred
  clicked? ;

\ Clicking it switches the variable between true and false.
: checkbox ( text length variable x y -- )
  3 pick text-width 32 + 24 place
  clicked? if dup @ 0= over ! then
  edge-colour rx ry 24 24 box
  field-colour rx 1+ ry 1+ 22 22 box
  @ if accent-colour rx 6 + ry 6 + 12 12 box then
  text-colour rx 32 + ry 4 + draw-text ;

\ Dragging it sets the variable to a number from 0 to max.
: slider ( variable max x y width -- )
  24 place
  held? if
    mouse-x rx - 0 max rw 1- min over rw 1- */ 2 pick !
  then
  edge-colour rx ry 10 + rw 4 box
  swap @ over min 0 max swap rw 12 - swap */
  accent-colour swap rx + ry 12 24 box ;

\ Shows how far n is on the way to max.
: progress ( n max x y width -- )
  16 place
  field-colour rect box
  >r 0 max r@ min rw r> */
  accent-colour rx ry 3 pick 16 box drop
  edge-colour rect frame ;

\ Windows. "x y width height window: name" creates one, which can be dragged by
\ its title. Windows do not cover each other for the mouse, so keep them apart.

32 constant title-height
0 value dragged  0 value drag-x  0 value drag-y

: window: ( x y width height "name" -- )
  create 2swap swap , , swap , , ;

: window-rect ( window -- )
  dup @ swap cell+ dup @ swap cell+ dup @ swap cell+ @ rect! ;

: drag-window ( window -- )
  dup window-rect title-height to rh
  mouse-pressed hover? and if
    dup to dragged  mouse-x rx - to drag-x  mouse-y ry - to drag-y
  then
  mouse-down 0= if 0 to dragged then
  dup dragged = if
    mouse-x drag-x - over !  mouse-y drag-y - over cell+ !
  then drop ;

\ Draws a window and moves the origin to below its title.
: window ( title length window -- )
  dup drag-window window-rect
  window-colour rect box
  title-colour rx ry rw title-height box
  edge-colour rect frame
  title-text-colour rx 8 + ry 8 + draw-text
  rx to origin-x  ry title-height + to origin-y
  s" x" rw 28 - -28 24 24 button if close-ui then ;

\ An example. Run it with: ui-demo

180 160 440 330 window: controls
680 220 420 300 window: picture
variable clicks  variable fancy  variable amount

: draw-controls
  s" Controls" controls window
  s" Clicks:" 20 20 label  clicks @ n>text 150 20 label
  s" Add one" 20 56 180 40 button if 1 clicks +! then
  s" Reset" 220 56 180 40 button if 0 clicks ! then
  s" Fancy picture" fancy 20 120 checkbox
  s" Amount:" 20 168 label  amount @ n>text 150 168 label
  amount 100 20 196 400 slider
  s" Uptime:" 20 250 label  uptime 1000 / n>text 150 250 label ;

: ray ( n -- ) \ one line of the picture
  dup $20000 * $20a0c0 + swap
  origin-x 20 + origin-y 240 + rot
  4 * origin-x + 20 + origin-y 20 + line ;

: draw-picture
  s" Picture" picture window
  fancy @ if
    amount @ 0 ?do i ray 5 +loop
  else
    amount @ 100 20 120 380 progress
  then ;

: draw-demo draw-controls draw-picture ;
: ui-demo ['] draw-demo run-ui ;
