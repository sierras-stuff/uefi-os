\ Frames: reading the keys and the mouse, and drawing when something has changed. The word that draws one frame is that of the
\ desktop most of the time. RUN-UI lends the screen to the interface of a command.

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

0 value ui-word                          \ draws a frame
0 value desktop-word                     \ the one of the desktop
0 value last-frame
: draw-ui ( -- ) \ Other tasks get no turn in the middle of a frame.
  alone
  0 to origin-x 0 to origin-y
  0 to current-window  top-so-far to top-window  0 to top-so-far
  0 to top-edge                          \ only the desktop has a menu bar
  ui-word execute ;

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

\ ---- Values that the process of a frame and the kernel both change, in turns. As for windows, a value only comes back from the
\ process if that has changed it.

structure
  cell: value-place
  cell: value-given
end-structure returned-size
16 returned-size table: returned-value  stays-in-kernel
0 value returned-count
: comes-back ( "name" -- ) ' >body  returned-count ['] returned-value need-entry value-place !  1 +to returned-count ;
  comes-back focus  comes-back dragged  comes-back drag-x  comes-back drag-y  comes-back press-x  comes-back press-y
  comes-back ui-key  comes-back top-so-far  comes-back closed  comes-back current-window  comes-back top-window
  comes-back top-edge  comes-back redraw  comes-back ui-running
: give-values { process | place -- }
  returned-count 0 do
    i returned-value value-place @ to place
    place @ i returned-value value-given !  place @ place process send-value
  loop ;
: take-values-back { process | place after -- }
  returned-count 0 do
    i returned-value value-place @ to place  place process get-value to after
    after i returned-value value-given @ <> if after place ! then
  loop ;

\ ---- An interface on the whole screen, for a command. Its word runs in a process with a canvas of its own. The keys, the mouse
\ and the loop stay here.

0 value whole-process  0 value whole-word  0 value whole-copies
: whole-ended ( process -- ) whole-process = if 0 to whole-process then ;
' whole-ended when-process-ends
: draw-whole ( xt -- ) \ in the process
  begin-frame execute  closed if close-ui false to closed then  end-frame ;
: whole-frame ( -- )
  whole-process 0= abort" the process of this interface has ended"
  whole-process share-values  whole-process give-values  whole-copies whole-process give-shared
  whole-word 1 0 ['] draw-whole whole-process start-in-process
  whole-process wait-for-process
  whole-copies whole-process take-shared                   \ also after an error
  whole-process finish-process  whole-process take-values-back ;
: begin-whole ( xt -- )
  to whole-word  process to whole-process  new-copies to whole-copies
  whole-process process-number @ to drawing-process  whole-process draws-itself
  0 0 ['] begin-canvas whole-process in-process ;
: end-whole ( -- ) whole-process ?dup if end-process then  whole-copies free-copies  0 to whole-copies ;

\ There is only one screen, and one set of these variables. The task of the
\ desktop has them most of the time, and lends them to the first task when that
\ runs an interface. UI-TASK says who has them now.
: check-screen ( -- )
  this-task first-task <> this-task ui-task @ <> and
  abort" only the first task can do this; use open-window" ;
: take-screen ( -- )
  alone  this-task ui-task !
  process-has-screen true to ui-running false to mouse-down 1 to frames-due ;
: run-frames ( xt -- ) begin-whole  begin ui-running while ['] whole-frame ui-frame repeat ;
: run-ui ( xt -- )
  user-mode c@ abort" only a command can do this; use open-window"
  check-screen
  definition-changes @  canvas?  ui-running  ui-word  ui-task @  drawing-process
  { word changes old-canvas? old-running old-word old-task old-process | thrown }
  take-screen
  word ['] run-frames catch dup to thrown if drop then
  end-whole  old-process to drawing-process
  old-task ui-task !  old-word to ui-word  old-running to ui-running  2 to frames-due  true to redraw
  old-canvas? 0= if false capture false canvas page then
  \ The line that started the interface defined nothing itself.
  changes definition-changes !  thrown throw ;

export run-ui
