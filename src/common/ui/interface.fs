\ Interfaces, part 1: frames, the mouse, and RUN-UI.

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
$b8d0e8 value selection-colour

16 constant char-size
: text-width ( length -- pixels ) char-size * ;
20 constant line-height                  \ of texts with several lines

\ The rectangle that drawing and mouse words work on, in screen coordinates

0 value rx  0 value ry  0 value rw  0 value rh
: rect!   ( x y width height -- ) to rh to rw to ry to rx ;
: rect    ( -- x y width height ) rx ry rw rh ;
: inside? ( x y -- flag ) ry - rh u< swap rx - rw u< and ;

\ Widgets are placed relative to the origin, which WINDOW moves.

0 value origin-x  0 value origin-y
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

\ Windows can overlap, and only the one on top may react to the mouse. Which one
\ that is follows from the previous frame: the last to be drawn there. 0 stands
\ for the desktop.

0 value current-window                   \ being drawn now
0 value top-window                       \ under the mouse
0 value top-so-far                       \ the same, for the frame being drawn
0 value press-window                     \ under the mouse at the last press
0 value top-edge                         \ no window is above it

\ The mouse. PRESS-X and PRESS-Y are where the button last went down.

0 value mouse-x  0 value mouse-y
0 value press-x  0 value press-y
false value mouse-down                   \ held down now
false value mouse-pressed                \ went down since the last frame
false value mouse-released               \ came up since the last frame
0 value wheel                            \ turned since then; down is positive

: read-mouse ( -- changed? )
  mouse-wheel to wheel
  mouse 1 and 0<>
  dup mouse-down 0= and to mouse-pressed
  dup 0= mouse-down and to mouse-released
  to mouse-down
  2dup mouse-y <> swap mouse-x <> or >r
  to mouse-y to mouse-x
  mouse-pressed if
    mouse-x to press-x  mouse-y to press-y  top-window to press-window
  then
  r> mouse-pressed or mouse-released or wheel or ;

\ Makes positions count from the corner of the screen again.
: no-window ( -- )
  0 to origin-x  0 to origin-y
  0 to current-window  0 to top-window  0 to press-window ;

\ Questions about the current rectangle

: hover?   ( -- flag )
  mouse-x mouse-y inside? current-window top-window = and ;
: grabbed? ( -- flag )
  press-x press-y inside? current-window press-window = and ;
: held?    ( -- flag ) mouse-down grabbed? and ;
: clicked? ( -- flag ) mouse-released grabbed? and hover? and ;

\ How far the wheel was turned, if that is meant for the window being drawn
: wheel-here ( -- n ) current-window top-window = if wheel else 0 then ;

\ Running an interface. UI-KEY is the key typed since the last frame, or 0.

false value ui-running
0 value ui-word
0 value ui-key
27 constant key-escape
0 value frames-due
: frame-soon ( -- ) frames-due 1 max to frames-due ;       \ In a process, this is a service.
: redraw-soon ( -- ) 2 to frames-due ;                    \ when the frame after the next one is needed, too
0 value last-frame

: close-ui ( -- ) false to ui-running ;
false value closed                       \ the x of a window was clicked

0 value desktop-word
\ Other tasks get no turn in the middle of a frame.
: draw-ui ( -- )
  alone
  0 to origin-x 0 to origin-y
  0 to current-window  top-so-far to top-window  0 to top-so-far
  0 to top-edge                          \ only the desktop has a menu bar
  ui-word desktop-word = if ui-word execute exit then    \ It has a canvas of its own.
  desktop-colour 0 0 screen-width screen-height box
  ui-word execute
  closed if close-ui false to closed then
  show ;

\ Draws after every input, once more to show what the input changed, and ten
\ times a second for interfaces that change by themselves. Esc closes it, except
\ for the desktop.
false value hold-keys                    \ The desktop has a window that is not ready for them.
: read-input ( -- )
  alone
  key? hold-keys ui-word desktop-word = and 0= and if key else 0 then to ui-key
  read-mouse ui-key or if 2 to frames-due then
  uptime last-frame - 100 >= if frame-soon then
  ui-key key-escape = ui-word desktop-word <> and if close-ui then ;
\ Does nothing while another task has the screen.
: ui-step ( xt -- drawn? )
  alone
  ui-task @ this-task <> if drop false exit then
  to ui-word  read-input
  frames-due 0= if false exit then
  -1 +to frames-due uptime to last-frame draw-ui true ;
: ui-frame ( xt -- ) ui-step 0= if 1 ms then ;

\ There is only one screen, and one set of these variables. The task of the
\ desktop has them most of the time, and lends them to the first task when that
\ runs an interface. UI-TASK says who has them now.
: check-screen ( -- )
  this-task first-task <> this-task ui-task @ <> and
  abort" only the first task can do this; use open-window" ;

: take-screen ( -- )
  alone  this-task ui-task !
  true canvas true to ui-running false to mouse-down 1 to frames-due ;

\ An interface can call this again, so put everything back. After an error, the
\ desktop takes the screen back itself.
: run-ui ( xt -- )
  check-screen
  definition-changes @  canvas?  ui-running  ui-word  ui-task @  to-canvas  \ A window can call this, too.
  { word changes old-canvas? old-running old-word old-task old-list }
  take-screen
  begin ui-running while word ui-frame repeat
  old-task ui-task !  old-word to ui-word  old-running to ui-running  2 to frames-due
  old-list from-canvas
  old-canvas? 0= if false capture false canvas page then
  \ The line that started the interface defined nothing itself.
  changes definition-changes ! ;

\ Errors go to the transcript, where the last one is now on line 1. Leaves out the
\ "error: " that it starts with.
: last-error ( -- text length ) 1 transcript 7 - 0 max swap 7 + swap ;
