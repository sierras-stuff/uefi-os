\ The state of an interface that the kernel and the processes share: colours, windows, the mouse, and what frames need.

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
: mix-part { from to percent shift -- n } \ of red, green or blue
  from shift rshift 255 and 100 percent - *  to shift rshift 255 and percent * +  50 + 100 /  shift lshift ;
: mix-colours { from to percent -- colour } \ 0 percent is the first one, and 100 the second
  from to percent 16 mix-part  from to percent 8 mix-part or  from to percent 0 mix-part or ;

\ Widgets are placed relative to the origin, which WINDOW moves.

0 value origin-x  0 value origin-y

\ Windows can overlap, and only the one on top may react to the mouse. Which one
\ that is follows from the previous frame: the last to be drawn there. 0 stands
\ for the desktop.

0 value current-window                   \ being drawn now
0 value top-window                       \ under the mouse
0 value top-so-far                       \ the same, for the frame being drawn
0 value press-window                     \ under the mouse at the last press
0 value top-edge                         \ no window is above it
0 value dragged  0 value drag-x  0 value drag-y    \ the one that the mouse moves, and where it has taken that
0 value open-bar                         \ the one whose menu is open, or 0

\ The mouse. PRESS-X and PRESS-Y are where the button last went down.

0 value mouse-x  0 value mouse-y
0 value press-x  0 value press-y
false value mouse-down                   \ held down now
false value mouse-pressed                \ went down since the last frame
false value mouse-released               \ came up since the last frame
0 value wheel                            \ turned since then; down is positive
500 value double-click-ms                \ the longest time between its two clicks

\ Makes positions count from the corner of the screen again.
: no-window ( -- )
  0 to origin-x  0 to origin-y
  0 to current-window  0 to top-window  0 to press-window ;

\ What an interface needs to know about its frames (kernel/ui/frames.fs). UI-KEY is the key typed since the last one, or 0.

false value ui-running
0 value ui-key
27 constant key-escape
0 value frames-due
\ For a process that draws whole frames (user/ui/frames.fs). It waits here until there is a reason for one, and gets a key or 0,
\ the mouse, and how far its wheel has turned. The kernel gives it the other values that it needs, too (kernel/ui/frames.fs).
: next-input ( -- key x y buttons turned ) true abort" only a process with the screen can wait for input" ;
: frame-soon ( -- ) frames-due 1 max to frames-due ;       \ In a process, this is a service.
: redraw-soon ( -- ) 2 to frames-due ;                    \ when the frame after the next one is needed, too
0 value frame-at                         \ when one is needed at a certain time, or 0
: frame-in ( ms -- ) 1 max uptime +  frame-at dup if min else drop then to frame-at ;    \ a service in a process as well
: close-ui ( -- ) false to ui-running ;
false value closed                       \ the x of a window was clicked

\ Errors go to the transcript, where the last one now ends on line 1. A long one has several lines there. Leaves out the "error: "
\ that it starts with. The text stays until the next error.
create error-text 3 transcript-width * 1+ allot
: last-error ( -- text length )
  0 error-text c!
  0 begin 1+ dup 3 < if dup 1+ transcript-continues? else false then while repeat
  begin dup while dup transcript error-text append-text  1- repeat drop
  error-text count 7 - 0 max swap 7 + swap ;

export origin-x origin-y ui-key close-ui mix-colours
export window-colour text-colour field-colour edge-colour accent-colour
