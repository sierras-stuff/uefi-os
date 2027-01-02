\ The process of the desktop (user/desktop), as the kernel sees it. It draws one frame after the other, and waits for input in
\ between (kernel/ui/frames.fs). The process draws on a canvas that it shares with the driver of the screen (user/desktop/canvas.fs). Only this
\ process may use the services below, as they control all windows and applications.

0 value desktop-process
: check-desktop ( -- ) caller desktop-process <> abort" only the desktop can do this" ;

comes-back open-bar                      \ with the values of kernel/ui/frames.fs

\ ---- Work for the task of the desktop. It starts processes, and calls SCHEDULE again, which is too much for a service. So these
\ services leave a note, and wait until that task has done it.

0 enum: nothing-wanted work-wanted work-done
nothing-wanted value work-state
0 value work-word  0 value work-a  0 value work-b  0 value work-result
: in-frame { a b word -- n } \ WORD: a b -- n
  check-desktop
  work-state work-done = if nothing-wanted to work-state  work-result exit then
  work-state nothing-wanted = if a to work-a  b to work-b  word to work-word  work-wanted to work-state then
  uptime 100 + caller process-quiet !  not-yet ;
: work-wanted? ( -- flag ) work-state work-wanted = ;
: do-work ( -- ) \ if there is some
  alone  work-wanted? 0= if exit then
  desktop-process take-values-back
  work-a work-b work-word execute to work-result
  desktop-process give-values  work-done to work-state  desktop-process stir ;

: begin-now ( a b -- n ) 2drop begin-windows 0 ;
: end-now   ( a b -- n ) 2drop end-windows 0 ;
: begin-windows-for ( -- ) 0 0 ['] begin-now in-frame drop ;
: end-windows-for   ( -- ) 0 0 ['] end-now in-frame drop ;
: draw-now  ( window b -- open? ) drop draw-open-window ;
: draw-open-window-for ( window -- open? ) 0 ['] draw-now in-frame ;
0 0 ' begin-windows-for service-by begin-windows
0 0 ' end-windows-for service-by end-windows
1 1 ' draw-open-window-for service-by draw-open-window
\ Other tasks go on during this, as it is a service that waits, until the process of a window is done or the time is over.
: await-window-for ( window -- )
  check-desktop  caller to waits-for-ends
  dup window-pending? if window-deadline caller process-quiet !  not-yet then  drop ;
1 0 ' await-window-for service-by await-window
: close-now ( window b -- n ) drop close-numbered 0 ;
: close-numbered-for ( window -- ) 0 ['] close-now in-frame drop ;
1 0 ' close-numbered-for service-by close-numbered

\ ---- The other services for it

: window-states-for { address room | n -- n }
  check-desktop
  open-count room min 0 ?do  i window-state  address i state-size * +  state-size to-caller  loop  open-count ;
2 1 ' window-states-for service-by window-states
: window-used-for ( window -- ) check-desktop window-used ;
1 0 ' window-used-for service-by window-used

\ A command can remove an application while the menu is being drawn.
: entry? ( n menu -- flag ) menu-size 0 swap within ;
: menu-size-for ( menu -- n ) check-desktop menu-size ;
1 1 ' menu-size-for service-by menu-size
: menu-titles-for ( -- text length ) check-desktop menu-titles answer ;
0 2 ' menu-titles-for service-by menu-titles
: entry-name-for ( n menu -- text length ) check-desktop  2dup entry? if entry-name else 2drop s" " then answer ;
2 2 ' entry-name-for service-by entry-name
: start-entry-for ( n menu -- ) check-desktop  2dup entry? if start-entry else 2drop then ;
2 0 ' start-entry-for service-by start-entry

\ The picture behind the windows. The process copies it after a change, and then needs memory of the same size.
: background-state ( -- change width height ) background-change background-wide background-high ;
: background-state-for ( -- change width height ) check-desktop background-state ;
0 3 ' background-state-for service-by background-state
: copy-background ( address bytes -- copied? ) background-bytes <> if drop false exit then  background-pixels swap background-bytes move true ;
: copy-background-for { address bytes -- copied? }
  check-desktop  bytes background-bytes <> if false exit then  background-pixels address bytes to-caller  true ;
2 1 ' copy-background-for service-by copy-background

0 1 service open-question  for-any-processor
0 1 service wants-name?  for-any-processor
: question-text-for ( -- text length ) check-desktop question-text answer ;
0 2 ' question-text-for service-by question-text
: question-choices-for ( -- text length ) check-desktop question-choices answer ;
0 2 ' question-choices-for service-by question-choices
: answer-question-for ( name length choice number -- ) check-desktop  2swap borrow 2swap answer-question ;
4 0 ' answer-question-for service-by answer-question
: passed-key-for ( -- char | 0 ) check-desktop passed-key ;
0 1 ' passed-key-for service-by passed-key

\ ---- The process, and what its task does

0 value frame-word  0 value prepare-word
: desktop-ended ( process -- )
  dup desktop-process <> if drop exit then
  process-number @ drawing-process = if 0 to drawing-process then  0 to desktop-process ;
' desktop-ended when-process-ends
: desktop-name ( process -- text length kind ) desktop-process = if s" desktop" desktop-kind else s" " other-kind then ;
' desktop-name names-processes
: end-desktop-process ( -- ) desktop-process ?dup if end-process then ;
: need-desktop-process ( -- )
  desktop-process if exit then
  process to desktop-process  desktop-process process-number @ to drawing-process
  desktop-process draws-itself  0 0 prepare-word desktop-process in-process  nothing-wanted to work-state ;
\ Only while the task has the screen, as RUN-UI has frames of its own.
: keep-drawing ( -- )
  alone  in-desktop @ 0=  ui-task @ this-task <> or if exit then
  need-desktop-process
  desktop-process process-state @ 0= if frame-word 1 0 ['] run-frames desktop-process start-in-process then
  desktop-process to frames-from ;
: check-desktop-process ( -- ) \ It only comes to an end after an error, which this throws.
  desktop-process dup if process-finished @ then if desktop-process finish-process then ;
\ During a frame, the process soon needs something again, so this does not wait if anything else can go on. Commands
\ still get their turns, as this task is not ALONE.
: desktop-turn ( -- )
  check-desktop-process keep-drawing wake-frames do-work end-wanted check-background
  frame-process if
    schedule-here  nothing-to-do? work-wanted? 0= and if wait-turn then
  else run-processes  frame-process 0= if 1 ms then then ;
' desktop-turn to desktop-word  ' end-desktop-process to end-desktop-word

\ The first word draws a frame, and the second one runs when the process begins.
: desktop-runs ( xt xt -- ) to prepare-word to frame-word ;

export desktop-runs background-state copy-background
