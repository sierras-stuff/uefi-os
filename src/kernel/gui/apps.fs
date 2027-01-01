\ The open windows of the desktop, and the work for the first task.

\ The open windows, from the bottom to the top. Each is a word that draws one.

16 constant max-apps
create apps max-apps cells allot
0 value app-count
0 value app-index                        \ the one being drawn
0 value app-depth                        \ how many numbers it found on the stack
\ A window that copies with Ctrl-C sets this in every frame. While a command runs,
\ Ctrl-C stops that all the same.
false value copies
-1 value raised                          \ the one to bring to the top, or -1
0 value raise-word                       \ the same, as its word, or 0

: app ( n -- address ) cells apps + ;
: add-app ( xt -- ) app-count app ! 1 +to app-count ;
: remove-app ( n -- )
  dup app dup cell+ swap rot app-count swap - 1- cells move
  -1 +to app-count
  0 app-count app ! ;                    \ so that FORGET can free its words
: opened? ( xt -- flag )
  false app-count 0 ?do over i app @ = or loop nip ;

: open-window ( xt -- )
  alone dup opened? if drop exit then
  app-count max-apps = if drop ." There are too many windows." cr exit then
  add-app ;

\ A window can have a process of its own, which then ends with it. It draws the window, maybe on
\ another processor. The other windows are drawn by the task of the desktop.
: own-host ( xt -- host | 0 ) find-host dup if dup host-owned @ 0= if drop 0 then then ;
: end-own ( xt -- ) own-host ?dup if end-host then ;
\ Windows whose processes may run commands, as these run in the kernel
16 constant max-command-apps
max-command-apps cells buffer: command-apps
0 value command-app-count
: may-command? ( xt -- flag ) false command-app-count 0 ?do over i cells command-apps + @ = or loop nip ;
: allow-commands ( xt -- ) \ from the next start of the application on
  part-of-program  { new }
  command-app-count 0 ?do
    new i cells command-apps + @ replaces? if new i cells command-apps + ! unloop exit then
  loop
  command-app-count max-command-apps = abort" too many applications may run commands"
  new command-app-count cells command-apps + !  1 +to command-app-count ;
: add-window { xt word new -- } \ WORD draws it in the process
  xt word new ['] new-host catch ?dup if new end-process throw then
  true swap host-owned ! ;
: new-app { xt | new -- }
  process to new  xt may-command? if may-command new process-rights ! then
  xt xt new add-window ;

\ For the first task. The desktop never stops in the middle of a frame.
: close-window ( xt -- )
  alone app-count 0 ?do
    dup i app @ = if i remove-app  0 to focus  leave then
  loop end-own ;

\ Jobs. The desktop leaves a word here for the first task to run.

variable job  0 job !
\ Whether typed keys are for a command instead of the desktop
: busy? ( -- flag ) job @ 0<>  key-task @ first-task <>  or ;

\ Opens a window, or brings it to the top. That has to wait until all of them
\ have been drawn.
: show-window ( xt -- ) alone dup open-window to raise-word ;

\ The same with a process. The word works there with copies of its variables. The first word, if it
\ is not 0, prepares these before the window is drawn for the first time.
: open-prepared ( xt xt -- )
  alone { prepare xt }
  xt own-host 0=  app-count max-apps <  and if
    xt new-app
    prepare if
      0 0 prepare  xt own-host host-process @  ['] in-process catch ?dup if xt end-own throw then
    then
  then xt show-window ;
: open-app ( xt -- ) 0 swap open-prepared ;

\ Someone has clicked the x of a window that has a process. If that wants to get signals, the first
\ task sends it one, as it may have to ask the user. Then the window stays until it has agreed.
0 value close-app-word                   \ see stop.fs
0 value closing-app
: may-close? { xt | host -- flag }
  xt own-host to host
  host 0= if true exit then
  host unresponsive? if true exit then
  host host-process @ process-signal @ 0= if true exit then
  busy? if ." A command is still running." cr else
    xt to closing-app  close-app-word job !
  then false ;

\ One that is on top and does not respond gets no keys, except that Ctrl-C closes it. If it is only
\ late, it gets them later. Those for the field of the Forth window do not have to wait.
0 value command-field
: check-top { host -- }
  app-index 1+ app-count = 0= if exit then
  host unresponsive? if
    true to copies  ui-key 3 = if true to closed  0 to ui-key then
  else host host-started @ focus command-field <> and to hold-keys then ;
: show-window-of ( host -- ) dup show-host check-top ;
: draw-app { xt | host -- }
  xt own-host to host
  host if host show-window-of else xt execute then ;

\ A window that causes an error is closed. Anything it leaves on the stack is
\ removed, or the stack would soon be full.
: run-app ( n -- )
  0 to current-window  app @
  depth 1- to app-depth
  ['] draw-app catch
  begin depth 1- app-depth > while nip repeat
  dup if ." That window has been closed." cr then
  dup 0= closed and if app-index app @ may-close? to closed then
  closed or if
    app-index app @ end-own
    app-index remove-app  -1 to raised  0 to focus  false to closed
  else
    \ Its menu counts as well.
    mouse-pressed press-window 0<> and
    press-window current-window = press-window current-window 1+ = or and
    if app-index to raised then
    1 +to app-index
  then ;

: raise-app ( -- )
  raise-word if
    app-count 0 ?do i app @ raise-word = if i to raised then loop
    0 to raise-word
  then
  raised 0< 0= if raised app @ raised remove-app add-app then ;

\ Shows the Forth window, which is defined later.
0 value show-forth-word

\ Errors go to the transcript, where the last one is now on line 1. Leaves out the
\ "error: " that it starts with.
: last-error ( -- text length ) 1 transcript 7 - 0 max swap 7 + swap ;

export open-app allow-commands
