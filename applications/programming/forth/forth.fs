\ The Forth window: the output, a line to type commands in, and those typed before. The commands run in the kernel,
\ which also has the output and the earlier lines. So nothing is lost when this window closes.

default-words file-words internals ui-words internals gui-words internals selection-words internals
part forth-window-words

max-line field: command

include applications/programming/forth/output.fs

\ Earlier lines

0 value history-at                       \ the one now in the field
0 value seen-lines                       \ how many there were in the last frame
: follow-lines ( -- ) \ after a new one, also of another window
  lines-entered dup seen-lines <> if dup to seen-lines  dup to history-at  0 scrolled ! then drop ;
: recall ( n -- )
  0 max  lines-entered min  to history-at
  history-at lines-entered = if command clear-field
  else history-at entered-line command set-field then ;

90 110 output-columns text-width 56 + lines-height 104 +
window: forth-frame

\ Keys

\ The part of the line before the cursor can be completed. The kernel does that, as it knows all words.
: complete ( -- )
  command field-text  command to field  field-cursor @  complete-line { text length cursor printed? }
  text length command set-field  cursor field-cursor !  printed? if 0 scrolled ! then ;
: command-key ( key -- )
  unshifted case
    key-up        of history-at 1- recall endof
    key-down      of history-at 1+ recall endof
    key-page-up   of 10 scroll-back endof
    key-page-down of -10 scroll-back endof
    key-tab       of complete endof
    key-copy      of copy-output endof
    key-switch    of next-window endof
  endcase ;
\ What was typed while a command ran, and what that did not read, comes before what is typed now.
: next-typed ( -- key | 0 )
  unread-key ?dup if
    ui-key if ui-key pass-key 0 to ui-key then exit
  then
  ui-key ?dup if 0 to ui-key exit then
  command typed-key ;
: take-keys ( -- entered? ) \ Drawing a frame for each key would be slow, so this takes all that there are, up to Enter.
  begin focus command = if next-typed else 0 then ?dup while
    dup key-enter = if drop true exit then
    dup command-key  command to field edit-field
  repeat false ;

\ Lines that another application suggests with OPEN-WITH. The first one is put in the field, and nothing runs without Enter.
\ Then the next one follows, unless the line was changed.

memory: suggestions
0 value suggested-at  0 value suggested-end    \ places in it: what has not been in the field yet
create suggested max-line 1+ allot  0 suggested c!    \ the one that was put there last
: next-suggestion { | text length size -- } \ leaves the field as it is if there is none
  0 suggested c!
  begin suggested-at suggested-end < while
    suggestions memory-at @ suggested-at + to text  suggested-end suggested-at - to length
    text length 10 first-of to size
    size 1+ length min +to suggested-at
    size if text size max-line min suggested place-text  suggested count command set-field exit then
  repeat ;
: suggest-lines { text length | place -- }
  length suggestions need-memory to place
  length 0 ?do text i + c@  dup 10 = over printable? or 0= if drop bl then  place i + c! loop
  0 to suggested-at  length to suggested-end  next-suggestion  select-nothing  0 scrolled !  command to focus ;
: enter-command ( -- )
  command field-text suggested count text=  suggested c@ 0<> and { as-suggested? }
  command field-text enter-line  command clear-field  select-nothing
  as-suggested? if next-suggestion else 0 suggested c!  0 to suggested-end then ;

: fit-forth ( -- )
  480 260 forth-frame resizable
  forth-frame window-width @ 56 - char-size / to output-columns
  forth-frame window-height @ 104 - line-height / to visible-lines  update-output ;
: draw-forth ( -- )
  fit-forth  s" Forth" forth-frame window
  follow-lines  wheel-here -3 * scroll-back
  draw-scrollbar draw-output  command tell-copies
  \ Without a focus, a key could get past those that were typed before it.
  focus 0= if command to focus then
  busy? if
    focus command = if
      command pass-typed  ui-key if ui-key command-key 0 to ui-key then
    then
    s" A command is running and gets the typed keys. Ctrl-C stops the command." output-columns min
    24 lines-height 32 + label
  else
    take-keys
    \ The keys are gone, so this only draws the field and handles the mouse.
    command 16 lines-height 24 + output-columns text-width 24 + text-field
    or if enter-command frame-soon then
  then ;
: show-prompt ( -- ) lines-entered dup to seen-lines to history-at  ['] draw-forth draw-with  command to focus ;

export show-prompt suggest-lines
