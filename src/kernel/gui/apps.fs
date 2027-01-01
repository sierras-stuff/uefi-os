\ The open windows of the desktop, and the work for the first task.

\ The open windows. Each is a word that draws one. In which order they lie on top of each other is up to the desktop
\ (user/desktop/order.fs), which only gets their numbers. No number is used twice.

structure
  cell: app-word
  cell: app-number
  cell: app-asked                        \ the last request to bring it to the top, or 0
  cell: app-used                         \ when it was last opened, brought to the top or clicked. Larger is later.
end-structure app-size
16 app-size table: app
0 value app-count
0 value app-time                         \ counts for the last three of these
: app-now ( -- n ) 1 +to app-time  app-time ;

: find-app ( xt -- address | 0 )
  app-count 0 ?do dup i app app-word @ = if drop i app unloop exit then loop drop 0 ;
: opened? ( xt -- flag ) find-app 0<> ;
: add-app ( xt -- )
  app-count ['] app need-entry { new }
  new app-word !  app-now new app-number !  0 new app-asked !  app-now new app-used !  1 +to app-count ;
: remove-app ( n -- )
  app-count 1- swap ?do i 1+ app i app app-size move loop
  -1 +to app-count
  app-count app app-size erase ;         \ so that FORGET can free its words

: open-window ( xt -- )
  alone dup opened? if drop else add-app frame-soon then ;
\ Opens a window, or brings it to the top.
: show-window ( xt -- )
  alone dup open-window  find-app { entry }
  app-now dup entry app-asked !  entry app-used !  frame-soon ;
: when-used ( xt -- n ) find-app dup if app-used @ then ;      \ 0 if it is not open
: newest-app { | found used -- xt | 0 }  \ the one that was used last
  app-count 0 ?do  i app app-used @ used > if i app app-word @ to found  i app app-used @ to used then  loop found ;

\ A window can have a process of its own, which then ends with it. It draws the window, maybe on
\ another processor. The other windows are drawn by the task of the desktop (DRAW-WINDOW in kernel/graphics/canvas.fs).
: own-host ( xt -- host | 0 ) find-host dup if dup host-owned @ 0= if drop 0 then then ;
: end-own ( xt -- ) own-host ?dup if end-host then ;
\ Windows whose processes may run commands, as these run in the kernel
16 8 table: command-app-place
0 value command-app-count
: may-command? ( xt -- flag ) false command-app-count 0 ?do over i command-app-place @ = or loop nip ;
: allow-commands ( xt -- ) \ from the next start of the application on
  part-of-program  { new }
  command-app-count 0 ?do
    new i command-app-place @ replaces? if new i command-app-place ! unloop exit then
  loop
  new command-app-count ['] command-app-place need-entry !  1 +to command-app-count ;
: add-window { xt word new -- } \ WORD draws it in the process
  xt word new ['] new-host catch ?dup if new end-process throw then
  true swap host-owned ! ;
: new-app { xt | new -- }
  process to new  xt may-command? if may-command new process-rights ! then
  xt xt new add-window ;

\ For the first task. The desktop never stops in the middle of a frame.
: close-window ( xt -- )
  alone app-count 0 ?do
    dup i app app-word @ = if i remove-app  0 to focus  leave then
  loop end-own ;

\ Jobs. The desktop leaves a word here for the first task to run.

variable job  0 job !
\ Whether typed keys are for a command instead of the desktop
: busy? ( -- flag ) job @ 0<>  key-task @ first-task <>  or ;

\ The same with a process. The word works there with copies of its variables. The first word, if it
\ is not 0, prepares these before the window is drawn for the first time.
: open-prepared ( xt xt -- )
  alone { prepare xt }
  xt own-host 0= if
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

\ A window that copies with Ctrl-C sets this in every frame. While a command runs,
\ Ctrl-C stops that all the same.
false value copies
\ The one on top gets no keys if it does not respond, except that Ctrl-C closes it. If it is only
\ late, it gets them later (KEYS-WAIT?).
: check-top { host -- }
  host unresponsive? if  true to copies  ui-key 3 = if true to closed  0 to ui-key then then ;
: draw-app { xt top? | host -- }
  xt own-host to host
  host if host show-host  top? if host check-top then
  else xt draw-window if 2 to frames-due then then ;

\ ---- What the desktop uses. It calls BEGIN-WINDOWS, DRAW-OPEN-WINDOW for each of them, and END-WINDOWS.

structure                                \ what it gets to know about a window
  cell: state-window                     \ its number
  cell: state-asked
  cell: state-used
end-structure state-size
state-size buffer: one-state
: open-count ( -- n ) app-count ;
: window-state ( n -- state )
  app  dup app-number @ one-state state-window !
  dup app-asked @ one-state state-asked !  app-used @ one-state state-used !  one-state ;
: window-states { address room -- n } \ fills in as many as there is room for, and returns how many there are
  open-count room min 0 ?do  i window-state  address i state-size * +  state-size move  loop  open-count ;
: numbered-app ( window -- address | 0 )
  app-count 0 ?do dup i app app-number @ = if drop i app unloop exit then loop drop 0 ;
: window-used ( window -- ) numbered-app ?dup if app-now swap app-used ! then ;

: begin-windows ( -- ) false to copies  begin-hosts ;
\ A window that causes an error is closed. Anything it leaves on the stack is removed, or the stack would soon be full.
0 value depth-before  0 value drawn-app
: draw-open-window ( window top? -- open? ) \ and leaves its picture
  no-picture  0 to current-window  swap numbered-app dup 0= if nip exit then  app-word @ dup to drawn-app swap
  depth 2 - to depth-before
  ['] draw-app catch
  begin depth 1- depth-before > while nip repeat
  dup if ." That window has been closed." cr then
  dup 0= closed and if drawn-app may-close? to closed then
  closed or dup if drawn-app close-window  false to closed  no-picture then  0= ;

\ Shows the Forth window, which is defined later.
0 value show-forth-word

export open-app allow-commands
export state-window state-asked state-used state-size window-states window-used begin-windows draw-open-window
