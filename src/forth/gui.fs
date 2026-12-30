\ The graphical desktop: a Forth interpreter in a window, along with any other
\ windows that are opened from it with OPEN-WINDOW.
\
\ A task of its own draws the desktop. What is entered there runs in the first
\ task, as at the text prompt, so the desktop does not have to wait for it.

wordlist gui-words

\ The open windows, from the bottom to the top. Each is a word that draws one.

16 constant max-apps
create apps max-apps cells allot
0 value app-count
0 value app-index                        \ the one being drawn
0 value app-depth                        \ how many numbers it found on the stack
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

\ Opens a window, or brings it to the top. That has to wait until all of them
\ have been drawn.
: show-window ( xt -- ) alone dup open-window to raise-word ;

\ A window that causes an error is closed. Anything it leaves on the stack is
\ removed, or the stack would soon be full.
: run-app ( n -- )
  0 to current-window  app @
  depth 1- to app-depth
  catch
  begin depth 1- app-depth > while nip repeat
  dup if ." That window has been closed." cr then
  closed or if
    app-index remove-app  -1 to raised  0 to focus  false to closed
  else
    mouse-pressed press-window 0<> and press-window current-window = and
    if app-index to raised then
    1 +to app-index
  then ;

: raise-app ( -- )
  raise-word if
    app-count 0 ?do i app @ raise-word = if i to raised then loop
    0 to raise-word
  then
  raised 0< 0= if raised app @ raised remove-app add-app then ;

\ Without this button, there would be no way back to a closed Forth window.
0 value forth-word                       \ draws the window
0 value show-forth-word
: forth-closed? ( -- flag ) forth-word opened? 0= ;
: forth-button ( -- )
  s" Forth" 20 20 120 40 button if show-forth-word execute then ;

\ Jobs. The desktop leaves a word here for the first task to run.

variable job  0 job !
\ Whether typed keys are for a command and not for the desktop
: busy? ( -- flag ) job @ 0<>  key-task @ first-task <>  or ;

\ A window that copies with Ctrl-C sets this in every frame. While a command runs,
\ Ctrl-C stops that all the same.
false value copies

false value desktop-works                \ whether it was drawn since it started
: draw-desktop ( -- )
  forth-closed? if forth-button then
  false to copies  0 to app-index  -1 to raised
  begin app-index app-count < while app-index run-app repeat
  raise-app  copies busy? 0= and takes-ctrl-c !  true to desktop-works ;

\ Drawing a frame for each key would be slow, so these take all that there are.
\ PASS-TYPED stops at Ctrl-W and leaves it in UI-KEY.
23 constant key-switch                   \ Ctrl-W, which is never for a command
: pass-typed ( -- )
  begin ui-key dup 0<> swap key-switch <> and while
    ui-key pass-key  key? if key else 0 then to ui-key
  repeat ;
\ What was typed while a command ran, and what that did not read, comes before
\ what is typed now.
: next-typed ( -- key | 0 )
  passed-key ?dup if
    ui-key if ui-key pass-key 0 to ui-key then exit then
  ui-key ?dup if 0 to ui-key exit then
  key? if key else 0 then ;

\ Command history

200 constant max-line
max-line field: command
16 constant history-size
create history history-size max-line cell+ * allot
0 value history-count                    \ lines entered so far
0 value history-at                       \ the one now in the field

: history-entry ( n -- address )
  history-size mod max-line cell+ * history + ;
: history-line ( n -- text length ) history-entry dup cell+ swap @ ;

: remember ( text length -- )
  history-count history-entry 2dup ! cell+ swap move
  1 +to history-count  history-count to history-at ;

: recall ( n -- )
  history-count history-size - 0 max max  history-count min  to history-at
  history-at history-count = if command clear-field
  else history-at history-line command set-field then ;

\ The interpreter window

20 constant visible-lines
variable scrolled                        \ lines scrolled back from the newest
variable lines-above                     \ the same, as the scroll bar counts

90 110 transcript-width char-size * 56 + visible-lines 20 * 104 +
window: forth-frame

: max-scroll ( -- n ) transcript-lines visible-lines - 0 max ;
: scroll-back ( n -- ) scrolled @ + 0 max max-scroll min scrolled ! ;

: draw-scrollbar ( -- )
  max-scroll scrolled @ - lines-above !
  lines-above transcript-lines visible-lines
  transcript-width char-size * 24 + 12 visible-lines 20 * scrollbar
  max-scroll lines-above @ - scrolled ! ;

: draw-transcript ( -- )
  visible-lines 0 do
    i scrolled @ + transcript
    16 visible-lines i - 1- 20 * 12 + label
  loop ;

: clear-stack ( ... -- ) begin depth while drop repeat ;

\ Runs the last line as the text prompt would. The text must stay in place,
\ because strings in it are used where they are.
: run-command ( -- )
  history-count 1- history-line
  2dup type space interpret-line
  state @ if ."  compiled" else ."  ok" then cr ;

: enter-command ( -- )
  0 scrolled !
  command field-text remember
  command clear-field
  ['] run-command job ! ;

\ Ctrl-W switches between this window and another, if there is one.
0 value other-window                     \ a word that shows it, or 0

: command-key ( key -- )
  unshifted case
    key-up        of history-at 1- recall endof
    key-down      of history-at 1+ recall endof
    key-page-up   of 10 scroll-back endof
    key-page-down of -10 scroll-back endof
    key-switch    of other-window ?dup if execute then endof
  endcase ;

: forth-window ( -- )
  s" Forth" forth-frame window
  current-window top-window = if wheel -3 * scroll-back then
  draw-scrollbar draw-transcript
  \ Without a focus, a key could get past those that were typed before it.
  focus 0= if command to focus then
  busy? if
    focus command = if
      pass-typed  ui-key if ui-key command-key 0 to ui-key then
    then
    s" Running. It gets what you type. Ctrl-C stops it."
    24 visible-lines 20 * 32 + label
  else
    false begin                          \ until Enter, or there are no more
      dup 0= focus command = and if next-typed else 0 then ?dup
    while
      dup key-enter = if 2drop true else
        dup command-key  command to field edit-field
      then
    repeat
    \ The keys are gone, so this only draws the field and handles the mouse.
    command 16 visible-lines 20 * 24 + transcript-width char-size * 24 + text-field
    or if enter-command then
  then ;

: show-forth ( -- ) ['] forth-window show-window  command to focus ;

' forth-window to forth-word
' show-forth to show-forth-word
' draw-desktop to desktop-word

\ The task that draws the desktop. It ends after CONSOLE, or if it fails.
0 value desktop-task
: desktop-alive? ( -- flag ) desktop-task dup if task-exists? then ;
\ Only while it has the screen, or it would undo the CLOSE-UI of a command.
: keep-running ( -- )
  alone ui-task @ this-task = if true to ui-running then ;
: desktop-loop ( -- )
  forth                                  \ so that any other list can be forgotten
  begin in-desktop @ while
    keep-running desktop-word ui-frame
  repeat ;
: desktop-main ( -- ) ['] desktop-loop catch drop  0 to desktop-task ;

\ Starts it if it is not there. If it could not draw even once, only the text prompt
\ is left.
: keep-desktop ( -- )
  alone desktop-alive? if exit then
  desktop-works if
    false to desktop-works  ['] desktop-main start-task to desktop-task
  else
    false in-desktop !  ." The desktop does not work." cr
  then ;

\ A command may have had the screen, and may have ended with an error.
: return-screen ( -- )
  alone desktop-alive? if desktop-task ui-task !  2 to frames-due then ;

: run-job ( -- )
  job @ catch dup if
    \ Errors of the system have been reported when they happened.
    dup -1 = over -28 = or 0= if cr ." error: nothing caught " dup 0 .r cr then
    clear-stack 0
  then drop
  return-screen
  \ While the desktop ends, it must not take keys that are for the text prompt.
  in-desktop @ if 0 job ! then ;

\ Shows the desktop and runs what is entered there, until CONSOLE. After an error
\ that nothing caught, or Ctrl-C while nothing runs, forth.c calls this again.
: run-desktop ( -- )
  definition-changes @ >r
  true canvas true capture  0 job !
  begin keep-desktop in-desktop @ while
    return-screen
    begin job @ 0= desktop-alive? and in-desktop @ and while 1 ms repeat
    job @ if run-job then
  repeat
  begin desktop-alive? while pause repeat
  0 takes-ctrl-c !  0 job !  no-window
  false capture false canvas page
  ." Type gui to return to the desktop." cr
  \ The commands have been added to the program already, and GUI defined nothing.
  r> definition-changes ! ;

\ While the file STARTUP runs, GUI and EDIT only prepare the windows.
true value starting
: enter-desktop ( -- )
  starting if exit then
  check-screen
  screen 0= abort" there is no screen"
  true in-desktop !  true to desktop-works  run-desktop ;

: gui ( -- )
  in-desktop @ if ." The GUI is already running." cr exit then
  show-forth enter-desktop ;

: start-desktop ( -- )
  false to starting
  screen 0= if exit then
  raise-word if ['] forth-window open-window else show-forth then
  enter-desktop ;

\ Leaves the desktop for a text prompt on the whole screen.
: console ( -- ) false in-desktop ! close-ui ;

public open-window gui console run-desktop start-desktop
