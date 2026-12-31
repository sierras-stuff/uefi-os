\ The Forth window: the output, a line to type commands in, and those typed before.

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
command to command-field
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
visible-lines line-height * constant lines-height
variable scrolled                        \ lines scrolled back from the newest
variable lines-above                     \ the same, as the scroll bar counts

90 110 transcript-width text-width 56 + lines-height 104 +
window: forth-frame

: max-scroll ( -- n ) transcript-lines visible-lines - 0 max ;
: scroll-back ( n -- ) scrolled @ + 0 max max-scroll min scrolled ! ;

: draw-scrollbar ( -- )
  max-scroll scrolled @ - lines-above !
  lines-above transcript-lines visible-lines
  transcript-width text-width 24 + 12 lines-height scrollbar
  max-scroll lines-above @ - scrolled ! ;

: draw-transcript ( -- )
  visible-lines 0 do
    i scrolled @ + transcript
    16 visible-lines i - 1- line-height * 12 + label
  loop ;

: clear-stack ( ... -- ) begin depth while drop repeat ;

\ Runs the last line as the text prompt would. The text must stay in place,
\ because strings in it are used where they are.
: run-command ( -- )
  history-count 1- history-line
  2dup type space interpret-line
  state @ if ."  compiled" else ."  ok" then cr ;

\ Does the same as typing the line would. Other windows use this, too.
: enter-line ( text length -- ) remember  0 scrolled !  ['] run-command job ! ;
: enter-command ( -- ) command field-text enter-line  command clear-field ;

\ Ctrl-W switches between this window and another, if there is one.
0 value other-window                     \ a word that shows it, or 0

: command-key ( key -- )
  unshifted case
    key-up        of history-at 1- recall endof
    key-down      of history-at 1+ recall endof
    key-page-up   of 10 scroll-back endof
    key-page-down of -10 scroll-back endof
    key-tab       of command to field  complete-name if 0 scrolled ! then endof
    key-switch    of other-window ?dup if execute then endof
  endcase ;

: forth-window ( -- )
  s" Forth" forth-frame window
  wheel-here -3 * scroll-back
  draw-scrollbar draw-transcript
  \ Without a focus, a key could get past those that were typed before it.
  focus 0= if command to focus then
  busy? if
    focus command = if
      pass-typed  ui-key if ui-key command-key 0 to ui-key then
    then
    s" Running. It gets the typed keys. Ctrl-C stops it."
    24 lines-height 32 + label
  else
    false begin                          \ until Enter, or there are no more
      dup 0= focus command = and if next-typed else 0 then ?dup
    while
      dup key-enter = if 2drop true else
        dup command-key  command to field edit-field
      then
    repeat
    \ The keys are gone, so this only draws the field and handles the mouse.
    command 16 lines-height 24 + transcript-width text-width 24 + text-field
    or if enter-command then
  then ;

: show-forth ( -- ) ['] forth-window show-window  command to focus ;

' show-forth to show-forth-word
' show-forth ' execute s" Forth" register
' draw-demo ' open-app s" Widgets" register
