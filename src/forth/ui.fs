\ Graphical user interface.
\
\ A program is a word that draws its whole interface with the words below. RUN-UI
\ calls it again and again. Nothing remembers the buttons between calls: BUTTON
\ draws one and returns true if it was just clicked. See UI-DEMO at the end.

wordlist ui-words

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
  alone rect!
  dup rx ry rw 1 box
  dup rx ry rh + 1- rw 1 box
  dup rx ry 1 rh box
  rx rw + 1- ry 1 rh box ;

variable line-x  variable line-y
: line    ( colour x1 y1 x2 y2 -- )
  alone 2swap line-y ! line-x !
  line-y @ - swap line-x @ - swap        \ colour dx dy
  2dup abs swap abs max                  \ colour dx dy steps
  1 max
  dup 1+ 0 do                            \ colour dx dy steps
    3 pick
    3 pick i * 2 pick / line-x @ +
    3 pick i * 3 pick / line-y @ +
    pixel
  loop 2drop 2drop ;

\ Windows can overlap, and only the one on top may react to the mouse. Which one
\ that is follows from the previous frame: the last to be drawn there. 0 stands
\ for the desktop.

0 value current-window                   \ being drawn now
0 value top-window                       \ under the mouse
0 value top-so-far                       \ the same, for the frame being drawn
0 value press-window                     \ under the mouse at the last press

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

\ Running an interface. UI-KEY is the key typed since the last frame, or 0.

false value ui-running
0 value ui-word
0 value ui-key
0 value frames-due
0 value last-frame

: close-ui ( -- ) false to ui-running ;
false value closed                       \ the x of a window was clicked

\ Other tasks get no turn in the middle of a frame.
: draw-ui ( -- )
  alone
  0 to origin-x 0 to origin-y
  0 to current-window  top-so-far to top-window  0 to top-so-far
  desktop-colour 0 0 screen-width screen-height box
  ui-word execute
  closed if close-ui false to closed then
  show ;

\ Draws after every input, once more to show what the input changed, and ten
\ times a second for interfaces that change by themselves. Esc closes it, except
\ for the desktop.
0 value desktop-word
: read-input ( -- )
  alone
  key? if key else 0 then to ui-key
  read-mouse ui-key or if 2 to frames-due then
  uptime last-frame - 100 >= if frames-due 1 max to frames-due then
  ui-key 27 = ui-word desktop-word <> and if close-ui then ;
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
  definition-changes @ >r  canvas? >r ui-running >r ui-word >r  ui-task @ >r
  >r take-screen
  begin ui-running while r@ ui-frame repeat
  r> drop  r> ui-task !
  r> to ui-word r> to ui-running 2 to frames-due
  r> 0= if false capture false canvas page then
  \ Whatever happened in there, the line that started it defined nothing.
  r> definition-changes ! ;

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

\ A vertical scroll bar for a list of which only some lines are visible. The
\ variable is the number of lines above the visible ones.
0 value bar-thumb                        \ height of the part that moves
0 value bar-range                        \ highest value of the variable
: scrollbar ( variable lines visible x y height -- )
  16 swap place
  2dup swap over max rh -rot */ 20 max rh min to bar-thumb
  - 0 max to bar-range
  held? if
    mouse-y ry - bar-thumb 2/ - 0 max
    bar-range rh bar-thumb - 1 max */ bar-range min over !
  then
  field-colour rect box  edge-colour rect frame
  @ 0 max bar-range min  rh bar-thumb - bar-range 1 max */ ry +
  accent-colour swap rx 2 + swap 12 bar-thumb box ;

\ Shows how far n is on the way to max.
: progress ( n max x y width -- )
  16 place
  field-colour rect box
  >r 0 max r@ min rw r> */
  accent-colour rx ry 3 pick 16 box drop
  edge-colour rect frame ;

\ Text fields. "size field: name" creates one. It consists of three cells, the
\ size, the length of the text and the position of the cursor, and the text.

0 value focus                            \ the field that gets what is typed
0 value field                            \ the one the words below work on

: field: ( size "name" -- ) create dup , 0 , 0 , allot align ;

: field-length ( -- address ) field cell+ ;
: field-cursor ( -- address ) field 2 cells + ;
: field-start  ( -- address ) field 3 cells + ;
: field-at     ( -- address ) field-start field-cursor @ + ;
: field-rest   ( -- n ) field-length @ field-cursor @ - ;

: field-text   ( field -- text length ) dup 3 cells + swap cell+ @ ;
: clear-field  ( field -- ) cell+ 0 over ! 0 swap cell+ ! ;
: set-field    ( text length field -- )
  alone to field  field @ min
  dup field-length ! dup field-cursor !  field-start swap move ;

: insert-char ( char -- )
  field-length @ field @ < if
    field-at dup 1+ field-rest move
    field-at c!  1 field-length +!  1 field-cursor +!
  else drop then ;
: delete-char ( -- ) \ the one after the cursor
  field-rest if
    field-at dup 1+ swap field-rest 1- move  -1 field-length +!
  then ;

\ The keyboard sends these codes for the editing keys.
 1 constant key-home    5 constant key-end
 2 constant key-left    6 constant key-right
16 constant key-up     14 constant key-down
25 constant key-page-up  22 constant key-page-down
 4 constant key-delete  8 constant key-backspace
10 constant key-enter  21 constant key-clear    \ Ctrl-U

: edit-field ( key -- )
  case
    key-backspace of
      field-cursor @ if -1 field-cursor +! delete-char then endof
    key-delete of delete-char endof
    key-left   of field-cursor @ 1- 0 max field-cursor ! endof
    key-right  of field-cursor @ 1+ field-length @ min field-cursor ! endof
    key-home   of 0 field-cursor ! endof
    key-end    of field-length @ field-cursor ! endof
    key-clear  of field clear-field endof
    dup 32 127 within if dup insert-char then
  endcase ;

: field-columns ( -- n ) rw char-size - char-size / ;
\ The first character that is visible, so that the cursor always is.
: field-scroll  ( -- n ) field-cursor @ field-columns - 1+ 0 max ;

: click-field ( -- )
  field to focus
  mouse-x rx - 8 - char-size / 0 max field-scroll +
  field-length @ min field-cursor ! ;

\ Returns true when Enter is pressed in it. Esc is left for RUN-UI.
: text-field ( field x y width -- entered? )
  32 place to field
  focus 0= if field to focus then
  mouse-pressed hover? and if click-field then
  field-colour rect box
  field focus = if accent-colour else edge-colour then rect frame
  false
  field focus = ui-key 27 <> and if
    ui-key key-enter = if drop true else ui-key edit-field then
    0 to ui-key
  then
  field-start field-scroll +
  field-length @ field-scroll - field-columns min
  text-colour rx 8 + ry 8 + draw-text
  field focus = uptime 500 / 1 and 0= and if
    accent-colour
    field-cursor @ field-scroll - char-size * rx + 7 + ry 5 + 2 22 box
  then ;

\ Windows. "x y width height window: name" creates one, which can be dragged by
\ its title.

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
  dup to current-window
  dup drag-window  dup window-rect
  mouse-x mouse-y inside? if dup to top-so-far then
  drop
  window-colour rect box
  title-colour rx ry rw title-height box
  edge-colour rect frame
  title-text-colour rx 8 + ry 8 + draw-text
  rx to origin-x  ry title-height + to origin-y
  s" x" rw 28 - -28 24 24 button if true to closed then ;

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

public origin-x origin-y frame line ui-key close-ui run-ui label button
public checkbox slider scrollbar progress field: field-text clear-field
public set-field text-field window: window ui-demo
