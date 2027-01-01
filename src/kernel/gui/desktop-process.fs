\ The process of the desktop (user/desktop), as the kernel sees it. It works like the process of a window (kernel/ui/hosts.fs):
\ the kernel starts a word in it for each frame, and adds its picture to the canvas. Only this process may use the services
\ below, as they control all windows and applications.

0 value desktop-process
: check-desktop ( -- ) caller desktop-process <> abort" only the desktop can do this" ;

\ ---- Values of the interface. Both sides change them during a frame, in turns. As for windows, a value only comes back from
\ the process if that has changed it.

13 constant desktop-value-count
create desktop-values
  ' focus >body ,  ' dragged >body ,  ' drag-x >body ,  ' drag-y >body ,  ' press-x >body ,  ' press-y >body ,
  ' ui-key >body ,  ' top-so-far >body ,  ' closed >body ,  ' current-window >body ,  ' top-window >body ,
  ' top-edge >body ,  ' open-bar >body ,
create values-given desktop-value-count cells allot
: give-values ( -- )
  desktop-value-count 0 do
    desktop-values i cells + @  dup @ dup values-given i cells + !  swap desktop-process send-value
  loop ;
: take-values-back { | place after -- }
  desktop-value-count 0 do
    desktop-values i cells + @ to place  place desktop-process get-value to after
    after values-given i cells + @ <> if after place ! then
  loop ;

\ ---- Its picture. It contains what was drawn since the last time, as the windows come in between.

0 value desktop-picture
0 value picture-scale                    \ for which SCREEN-SCALE it is drawn
: take-desktop-picture { | start length -- }
  desktop-picture 0= if picture-bytes 4096 / pages dup 0= abort" there is not enough memory" to desktop-picture then
  picture-ends desktop-process get-value to length  desktop-process get-value to start
  start picture-ends nip desktop-process send-value
  start negate +to length
  screen-scale picture-scale <> if exit then
  length 0 picture-bytes 1+ within 0= abort" the desktop has made no valid picture"
  start desktop-picture length desktop-process copy-from-process
  desktop-picture length valid-picture? 0= abort" the desktop has made no valid picture"
  desktop-picture length desktop-process add-picture ;

\ ---- Work for the task that waits for the frame. Windows cannot be drawn in a service, as this can run the words of a program,
\ and SCHEDULE again. So these services leave a note, and wait until that task has done it.

0 enum: nothing-wanted work-wanted work-done
nothing-wanted value work-state
0 value work-word  0 value work-a  0 value work-b  0 value work-result
: in-frame { a b word -- n } \ WORD: a b -- n
  check-desktop
  work-state work-done = if nothing-wanted to work-state  work-result exit then
  work-state nothing-wanted = if a to work-a  b to work-b  word to work-word  work-wanted to work-state then
  not-yet ;
: do-work ( -- )
  take-values-back take-desktop-picture
  work-a work-b work-word execute to work-result
  screen-scale picture-scale <> if desktop-process share-values  screen-scale to picture-scale then
  give-values  work-done to work-state ;

: begin-now ( a b -- n ) 2drop begin-windows 0 ;
: end-now   ( a b -- n ) 2drop end-windows 0 ;
: begin-windows-for ( -- ) 0 0 ['] begin-now in-frame drop ;
: end-windows-for   ( -- ) 0 0 ['] end-now in-frame drop ;
: draw-open-window-for ( window top? -- open? ) ['] draw-open-window in-frame ;
0 0 ' begin-windows-for service-by begin-windows
0 0 ' end-windows-for service-by end-windows
2 1 ' draw-open-window-for service-by draw-open-window

\ ---- The other services for it

: window-states-for { address room | n -- n }
  check-desktop
  open-count room min 0 ?do  i window-state  address i state-size * +  state-size to-caller  loop  open-count ;
2 1 ' window-states-for service-by window-states
: window-used-for ( window -- ) check-desktop window-used ;
1 0 ' window-used-for service-by window-used

: check-menu ( n menu -- n menu ) check-desktop  2dup menu-size 0 swap within 0= abort" there is no such entry" ;
: menu-size-for ( menu -- n ) check-desktop menu-size ;
1 1 ' menu-size-for service-by menu-size
: entry-name-for ( n menu -- text length ) check-menu entry-name answer ;
2 2 ' entry-name-for service-by entry-name
: start-entry-for ( n menu -- ) check-menu start-entry ;
2 0 ' start-entry-for service-by start-entry

0 1 service open-question
0 1 service wants-name?
: question-text-for ( -- text length ) check-desktop question-text answer ;
0 2 ' question-text-for service-by question-text
: question-choices-for ( -- text length ) check-desktop question-choices answer ;
0 2 ' question-choices-for service-by question-choices
: answer-question-for ( name length choice number -- ) check-desktop  2swap borrow 2swap answer-question ;
4 0 ' answer-question-for service-by answer-question
: passed-key-for ( -- char | 0 ) check-desktop passed-key ;
0 1 ' passed-key-for service-by passed-key

\ ---- A frame

0 value frame-word  0 value prepare-word
: end-desktop-process ( -- )
  desktop-process 0  to desktop-process  ?dup if dup process-exists? if end-process else drop then then ;
: need-desktop-process ( -- )
  desktop-process process-exists? if exit then
  process to desktop-process  desktop-process give-picture  0 0 prepare-word desktop-process in-process ;
: frame-done? ( -- flag ) desktop-process process-finished @ ;
: wait-for-frame ( -- ) \ The process can get done in SCHEDULE-HERE. WAIT-TURN would then wait for nothing.
  begin frame-done? 0= while
    schedule-here
    work-state work-wanted = if do-work else  nothing-runs? frame-done? 0= and if wait-turn then  then  check-stop
  repeat ;
: frame-in-process ( -- )
  alone need-desktop-process
  nothing-wanted to work-state  screen-scale to picture-scale
  desktop-process share-values give-values
  frame-word 1 0 ['] draw-picture-of desktop-process start-in-process
  wait-for-frame  desktop-process finish-process  take-values-back take-desktop-picture ;
' end-desktop-process to end-desktop-word

\ The first word draws a frame, and the second one runs when the process begins.
: desktop-runs ( xt xt -- ) to prepare-word to frame-word  ['] frame-in-process to desktop-word ;

export desktop-runs
