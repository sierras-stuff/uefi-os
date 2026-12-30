\ The graphical desktop: a Forth interpreter in a window, along with any other
\ windows that are opened from it with OPEN-WINDOW.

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
  -1 +to app-count ;
: opened? ( xt -- flag )
  false app-count 0 ?do over i app @ = or loop nip ;

: open-window ( xt -- )
  dup opened? if drop exit then
  app-count max-apps = if drop ." There are too many windows." cr exit then
  add-app ;

\ Opens a window, or brings it to the top. That has to wait until all of them
\ have been drawn.
: show-window ( xt -- ) dup open-window to raise-word ;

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

false value desktop-works                \ whether it was drawn since it started
: draw-desktop ( -- )
  forth-closed? if forth-button then
  0 to app-index  -1 to raised
  begin app-index app-count < while app-index run-app repeat
  raise-app  true to desktop-works ;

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

\ Runs a line as the text prompt would. The text must stay in place, because
\ strings in it are used where they are.
: run-line ( text length -- )
  2dup type space
  ['] interpret-line catch-ui
  if clear-stack else
    state @ if ."  compiled" else ."  ok" then cr
  then ;

: enter-command ( -- )
  0 scrolled !
  command field-text remember
  command clear-field
  history-count 1- history-line run-line ;

\ Ctrl-W switches between this window and another, if there is one.
23 constant key-switch
0 value other-window                     \ a word that shows it, or 0

: command-key ( key -- )
  case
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
  focus command = if ui-key command-key then
  command 16 visible-lines 20 * 24 + transcript-width char-size * 24 + text-field
  if enter-command then
  \ What the user leaves on the stack is meant to stay there.
  depth to app-depth ;

: show-forth ( -- ) ['] forth-window show-window  command to focus ;

\ A window or a key must not lead to a word that FORGET has removed. Such a
\ window closes the next time that it would be drawn.
: lost-window ( -- ) true to closed ;
: forget ( "name" -- )
  forget
  app-count 0 ?do
    i app @ word-exists? 0= if ['] lost-window i app ! 0 to focus then
  loop
  raise-word word-exists? 0= if 0 to raise-word then
  other-window word-exists? 0= if 0 to other-window then ;

' forth-window to forth-word
' show-forth to show-forth-word
' draw-desktop to desktop-word

\ Shows the desktop until CONSOLE. An error that nothing caught, or Ctrl-C, ends
\ RUN-UI, and then forth.c calls this again. If the desktop itself is what fails,
\ only the text prompt is left.
: run-desktop ( -- )
  begin in-desktop @ while
    desktop-works if
      false to desktop-works  0 to ui-word  false to ui-running
      true capture  ['] draw-desktop run-ui
    else
      false in-desktop !  ." The desktop does not work." cr
    then
  repeat
  no-window
  false capture false canvas page
  ." Type gui to return to the desktop." cr ;

\ While the file STARTUP runs, GUI and EDIT only prepare the windows.
true value starting
: enter-desktop ( -- )
  starting if exit then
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

public open-window forget gui console run-desktop start-desktop
