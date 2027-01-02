\ Frames. A process draws them in a loop of its own (user/ui/frames.fs): that of the desktop most of the time, and that of RUN-UI
\ while a command has the screen. What is left for the kernel is to pass on the keys and the mouse, to say when it is time for a
\ frame, and to keep the values the same that both sides use.

\ ---- Values that the process and the kernel both change. As for windows, a value only comes back if the process has changed it
\ and the kernel has not, as commands go on during a frame.

structure
  cell: value-place
  cell: value-given
end-structure returned-size
20 returned-size table: returned-value  stays-in-kernel
0 value returned-count
: comes-back ( "name" -- ) ' >body  returned-count ['] returned-value need-entry value-place !  1 +to returned-count ;
  comes-back focus  comes-back dragged  comes-back drag-x  comes-back drag-y  comes-back press-x  comes-back press-y
  comes-back ui-key  comes-back top-so-far  comes-back closed  comes-back current-window  comes-back top-window
  comes-back top-edge  comes-back press-window  comes-back wheel  comes-back mouse-x  comes-back mouse-y
  comes-back mouse-down  comes-back mouse-pressed  comes-back mouse-released
: give-values { process | place -- }
  returned-count 0 do
    i returned-value value-place @ to place
    place @ i returned-value value-given !  place @ place process send-value
  loop ;
: take-values-back { process | place given after -- }
  returned-count 0 do
    i returned-value value-place @ to place  i returned-value value-given @ to given  place process get-value to after
    after given <>  place @ given = and if after place ! then
  loop ;

\ ---- The process of a command's interface

0 value whole-process  0 value whole-copies
: shared-copies ( process -- copies | 0 ) whole-process = if whole-copies else 0 then ;

\ ---- One frame. There is one set of these values, so only one process can have a frame at a time.

0 value frames-from                      \ the process that may begin one, or 0
0 value frame-process                    \ the one that draws one now, or 0
0 value last-frame                       \ when the last one began
false value frames-stopped               \ A command needs a moment without a frame.
false value frames-work                  \ whether one has been completed since this was set to false
: give-frame { process -- }
  process share-values  process give-values
  redraw if true ['] redraw >body process send-value  false to redraw then
  process shared-copies process give-shared  process to frame-process ;
: take-frame { process -- }
  process shared-copies process take-shared  process take-values-back  0 to frame-process  true to frames-work ;
: frames-ended ( process -- )
  dup frames-from = if 0 to frames-from then  dup frame-process = if 0 to frame-process then
  whole-process = if 0 to whole-process then ;
' frames-ended when-process-ends

\ ---- When it is time for one: after every input, once more to show what the input changed, ten times a second for
\ interfaces that change by themselves, and when one of them has asked for it with FRAME-IN.

0 value keys-held-word                   \ whether the desktop has a window that is not ready for them (kernel/gui/desktop.fs)
: keys-held? ( -- flag ) whole-process if false else keys-held-word dup if execute then then ;
\ Keys that cannot be passed on have to wait, or they would be lost. After Ctrl-C, they belong to the next reader.
: key-ready? ( -- flag )
  typed? passed-room 0<> and  interrupted c@ 0= and  dup if drop keys-held? 0= then ;
: mouse-changed? ( -- flag )
  mouse 1 and 0<> mouse-down <>  swap mouse-y <> or  swap mouse-x <> or  wheel-turned @ 0<> or ;
: frame-wanted? ( process -- flag )
  frames-from <> frames-stopped or if false exit then
  key-ready? mouse-changed? or if redraw-soon then
  uptime last-frame - 100 >= if frame-soon then
  frame-at if uptime frame-at >= if 0 to frame-at frame-soon then then  frames-due 0<> ;
: next-input-for ( -- key x y buttons turned )
  caller frame-process = if caller take-frame then
  caller frame-wanted? 0= if uptime 100 + frame-at ?dup if min then caller process-quiet !  not-yet then
  -1 +to frames-due  uptime to last-frame
  key-ready? if take-typed else 0 then  mouse  mouse-wheel  caller give-frame ;
0 5 ' next-input-for service-by next-input
\ The process is left out until then, so whoever keeps it going has to call this often.
: wake-frames ( -- )
  alone  frames-from 0=  frame-process or if exit then
  frames-from frame-wanted? if false frames-from process-quiet ! then ;

\ Commands go on during a frame. One that takes away what the frame uses, such as a window that has just got a key, has to wait
\ until the frame is complete, and keeps the next one from beginning. After Ctrl-C, RETURN-SCREEN (kernel/gui/desktop.fs) ends this. Without a
\ task that has the screen, no frame goes on.
: between-frames ( i*x xt -- j*x )
  true to frames-stopped  begin frame-process 0<> ui-task @ 0<> and while 1 ms repeat
  catch  false to frames-stopped  throw ;

\ ---- An interface on the whole screen, for a command. Its word runs in a process with a canvas of its own.

: begin-whole ( -- )
  process to whole-process  new-copies to whole-copies
  whole-process process-number @ to drawing-process  whole-process draws-itself  whole-process to frames-from ;
: run-whole-frames ( xt -- )
  begin-whole  1 0 ['] run-whole whole-process start-in-process
  begin
    whole-process 0= abort" the process of this interface has ended"
  whole-process process-finished @ 0= while
    wake-frames schedule-here
    frame-process if nothing-to-do? if wait-turn then else 1 ms then
  repeat
  whole-copies whole-process take-shared                   \ also after an error
  whole-process finish-process  whole-process take-values-back ;
: end-whole ( -- ) whole-process ?dup if end-process then  whole-copies free-copies  0 to whole-copies ;

\ There is only one screen, and one set of these variables. The task of the
\ desktop has them most of the time, and lends them to the first task when that
\ runs an interface. UI-TASK says who has them now.
: check-screen ( -- )
  this-task first-task <> this-task ui-task @ <> and
  abort" only the first task can do this; use open-window" ;
: take-screen ( -- )
  alone  this-task ui-task !  0 to frames-from
  process-has-screen true to ui-running false to mouse-down 1 to frames-due ;
: run-ui ( xt -- )
  user-mode c@ abort" only a command can do this; use open-window"
  check-screen
  definition-changes @  canvas?  ui-running  ui-task @  drawing-process
  { word changes old-canvas? old-running old-task old-process | thrown }
  ['] take-screen between-frames
  word ['] run-whole-frames catch dup to thrown if drop then
  end-whole  old-process to drawing-process
  old-task ui-task !  old-running to ui-running  2 to frames-due  true to redraw
  old-canvas? 0= if false capture false canvas page then
  \ The line that started the interface defined nothing itself.
  changes definition-changes !  thrown throw ;

export run-ui
