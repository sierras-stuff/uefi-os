\ The Forth window: the output, a line to type commands in, and those typed before. The commands run in the kernel,
\ which also has the output and the earlier lines. So nothing is lost when this window closes.

default-words file-words internals ui-words internals gui-words internals
part forth-window-words

max-line field: command

\ Earlier lines

0 value history-at                       \ the one now in the field
0 value seen-lines                       \ how many there were in the last frame
variable scrolled                        \ lines scrolled back from the newest
: follow-lines ( -- ) \ after a new one, also of another window
  lines-entered dup seen-lines <> if dup to seen-lines  dup to history-at  0 scrolled ! then drop ;
: recall ( n -- )
  0 max  lines-entered min  to history-at
  history-at lines-entered = if command clear-field
  else history-at entered-line command set-field then ;

\ The output

20 constant visible-lines
visible-lines line-height * constant lines-height
variable lines-above                     \ the same as SCROLLED, as the scroll bar counts

90 110 transcript-width text-width 56 + lines-height 104 +
window: forth-frame

: max-scroll ( -- n ) transcript-lines visible-lines - 0 max ;
: scroll-back ( n -- ) scrolled @ + 0 max max-scroll min scrolled ! ;
: draw-scrollbar ( -- )
  max-scroll scrolled @ - lines-above !
  lines-above transcript-lines visible-lines
  transcript-width text-width 24 + 12 lines-height scrollbar
  max-scroll lines-above @ - scrolled ! ;
: draw-output ( -- )
  scrolled @ visible-lines transcript-part { text length | size }
  visible-lines 0 do
    text length 10 first-of to size
    text size 16 i line-height * 12 + label
    size 1+ length min to size  size +to text  size negate +to length
  loop ;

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

: draw-forth ( -- )
  s" Forth" forth-frame window
  follow-lines  wheel-here -3 * scroll-back
  draw-scrollbar draw-output
  \ Without a focus, a key could get past those that were typed before it.
  focus 0= if command to focus then
  busy? if
    focus command = if
      command pass-typed  ui-key if ui-key command-key 0 to ui-key then
    then
    s" Running. It gets the typed keys. Ctrl-C stops it."
    24 lines-height 32 + label
  else
    take-keys
    \ The keys are gone, so this only draws the field and handles the mouse.
    command 16 lines-height 24 + transcript-width text-width 24 + text-field
    or if command field-text enter-line  command clear-field  frame-soon then
  then ;
: show-prompt ( -- ) lines-entered dup to seen-lines to history-at  ['] draw-forth draw-with  command to focus ;

export show-prompt
