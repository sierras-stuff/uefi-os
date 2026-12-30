\ The graphical desktop: a menu bar, a Forth interpreter in a window, and any other
\ windows that are opened with OPEN-WINDOW or from the menu.
\
\ A task of its own draws the desktop. What is entered there runs in the first
\ task, as at the text prompt, so the desktop does not have to wait for it.
\
\ This file has the windows and the work for the first task. The other files of this
\ folder have the menu, the Forth window, and the desktop itself.

default-words file-words internals ui-words internals
part gui-words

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

\ For the first task. The desktop never stops in the middle of a frame.
: close-window ( xt -- )
  alone app-count 0 ?do
    dup i app @ = if i remove-app  0 to focus  leave then
  loop drop ;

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

\ Jobs. The desktop leaves a word here for the first task to run.

variable job  0 job !
\ Whether typed keys are for a command instead of the desktop
: busy? ( -- flag ) job @ 0<>  key-task @ first-task <>  or ;

\ Shows the Forth window, which is defined later.
0 value show-forth-word

\ Errors go to the transcript, where the last one is now on line 1. Leaves out the
\ "error: " that it starts with.
: last-error ( -- text length ) 1 transcript 7 - 0 max swap 7 + swap ;
