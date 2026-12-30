\ A text editor in a window. It holds one file, and keeps it when the window is
\ closed, so closing never loses anything.

wordlist editor-words

131072 constant ed-size
22 constant ed-rows
64 constant ed-columns

ed-size buffer: ed-text
create ed-name max-name 1+ allot  0 ed-name c!
create ed-status 65 allot  0 ed-status c!   \ a message, until the next change

0 value ed-length
0 value ed-cursor                        \ as an offset in the text
0 value ed-goal                          \ column to keep when moving up and down
variable ed-top                          \ first visible line
0 value ed-left                          \ first visible column
false value ed-changed                   \ differs from the file
0 value ed-edits                         \ changes made so far
-1 value ed-stamp                        \ FILE-STAMP of the file as we know it
false value ed-run-next                  \ run the text after drawing

180 200 ed-columns char-size * 56 + ed-rows 20 * 126 + window: editor-frame

: say ( text length -- )
  64 min dup ed-status c!  ed-status 1+ swap move ;
\ Errors go to the transcript, where the last one is now on line 1. Leave out
\ the "error: " that it starts with.
: say-error ( -- ) 1 transcript 7 - 0 max swap 7 + swap say ;

\ Positions in the text

: ed-at      ( position -- address ) ed-text + ;
: line-start ( position -- position )
  begin dup 0> if dup 1- ed-at c@ 10 <> else false then while 1- repeat ;
: line-end   ( position -- position )
  dup ed-at ed-length 2 pick - 10 scan drop nip ed-text - ;
: next-line  ( position -- position ) line-end 1+ ed-length min ;
: line-at    ( line -- position ) 0 swap 0 ?do next-line loop ;

: ed-lines      ( -- n ) ed-text ed-length 10 count-char 1+ ;
: cursor-line   ( -- n ) ed-text ed-cursor 10 count-char ;
: cursor-column ( -- n ) ed-cursor dup line-start - ;
: cursor-to     ( line column -- ) \ or to the end, if the line is shorter
  swap line-at tuck line-end >r + r> min to ed-cursor ;
: set-goal      ( -- ) cursor-column to ed-goal ;

: scroll-text ( lines -- )
  ed-top @ + ed-lines ed-rows - min 0 max ed-top ! ;
: show-cursor ( -- ) \ scrolls to it
  cursor-line ed-top @ min  cursor-line ed-rows - 1+ max  ed-top !
  cursor-column ed-left min  cursor-column ed-columns - 1+ max  to ed-left ;

\ Changing the text

: ed-touch ( -- ) true to ed-changed  1 +to ed-edits  0 ed-status c! ;

: ed-insert ( char -- )
  ed-length ed-size < if
    ed-cursor ed-at dup 1+ ed-length ed-cursor - move
    ed-cursor ed-at c!  1 +to ed-length  1 +to ed-cursor  ed-touch
  else drop s" the text is too long" say then ;
: ed-delete ( -- )
  ed-cursor ed-length < if
    ed-cursor ed-at dup 1+ swap ed-length ed-cursor - 1- move
    -1 +to ed-length  ed-touch
  then ;

\ Files

: ed-load ( name length -- )
  2dup file-stamp dup -1 = if
    to ed-stamp  0 to ed-length
  else
    >r 2dup read-file
    dup ed-size > if free-file true abort" that file is too large to edit" then
    2dup ed-text swap move  dup to ed-length  free-file  r> to ed-stamp
  then
  ed-name place-text
  false to ed-changed  0 ed-status c!
  ed-cursor ed-length min to ed-cursor  set-goal show-cursor ;

: ed-open ( name length -- )
  alone check-name
  2dup ed-name count text= if
    ed-changed if 2drop exit then
  else
    ed-changed abort" the editor has unsaved changes; save or discard them"
    0 to ed-cursor
  then ed-load ;

: ed-store ( -- )
  \ LOAD joins files together, so make sure that the last line is complete.
  ed-length 0> ed-length ed-size < and if
    ed-length 1- ed-at c@ 10 <> if
      10 ed-length ed-at c!  1 +to ed-length
    then
  then
  ed-name count file-stamp ed-stamp <>
  abort" the file was changed elsewhere; try edit-as"
  ed-text ed-length ed-name count write-file
  ed-name count file-stamp to ed-stamp  false to ed-changed ;
: ed-save ( -- )
  ['] ed-store catch if say-error else s" saved" say then ;

\ Running the text. It does not become part of the program that SAVE writes,
\ because it has its own file.

: ed-evaluate ( -- )
  ed-text ed-length evaluate
  state @ abort" the last definition is not finished" ;

: show-error ( -- ) \ moves the cursor to it
  error-place ed-text - dup 0 ed-length 1+ within if
    1- 0 max to ed-cursor set-goal show-cursor
  else drop then ;

\ This runs in the first task, like commands in the Forth window.
: ed-job ( -- )
  state @ if s" first finish the definition in the Forth window" say exit then
  ." running " ed-name count type cr
  s" running; Ctrl-C stops it" say
  loading @ >r true loading !
  ['] ed-evaluate catch
  r> loading !
  if show-error say-error else
    0 transcript nip if cr then s" finished" say
  then
  \ What was typed in the editor is not for the Forth window.
  begin passed-key 0= until ;
\ The text must not change meanwhile.
: ed-running? ( -- flag ) job @ ['] ed-job = ;
: ed-run ( -- )
  busy? if s" a command is still running" say else ['] ed-job job ! then ;

\ Keys

19 constant key-save  18 constant key-run     \ Ctrl-S and Ctrl-R

: ed-vertical ( lines -- )
  cursor-line + 0 max ed-lines 1- min ed-goal cursor-to ;

: ed-other-key ( key -- )
  case
    key-left   of ed-cursor 1- 0 max to ed-cursor endof
    key-right  of ed-cursor 1+ ed-length min to ed-cursor endof
    key-home   of ed-cursor line-start to ed-cursor endof
    key-end    of ed-cursor line-end to ed-cursor endof
    key-delete of ed-delete endof
    key-backspace of ed-cursor if -1 +to ed-cursor ed-delete then endof
    key-enter  of 10 ed-insert endof
    9          of bl ed-insert bl ed-insert endof
    dup 32 127 within if dup ed-insert then
  endcase ;

: ed-key ( key -- )
  case
    key-up        of -1 ed-vertical endof
    key-down      of 1 ed-vertical endof
    key-page-up   of 1 ed-rows - ed-vertical endof
    key-page-down of ed-rows 1- ed-vertical endof
    key-save      of ed-save endof
    key-run       of true to ed-run-next endof
    key-switch    of show-forth endof
    dup ed-other-key set-goal
  endcase
  show-cursor ;

\ The window

create ed-title max-name 20 + allot
: title-text ( -- text length )
  ed-name count ed-title place-text
  ed-changed if
    s"  (changed)" ed-title count + swap move  ed-title c@ 10 + ed-title c!
  then ed-title count ;

: click-text ( -- )
  ed-text to focus
  mouse-y ry - 20 / ed-top @ + ed-lines 1- min
  mouse-x rx - 8 + char-size / ed-left +
  cursor-to set-goal ;

: draw-line ( position row -- )
  >r dup ed-left + swap line-end over - 0 max ed-columns min
  swap ed-at swap  16 r> 20 * 14 + label ;

: draw-text-area ( -- )
  16 12 ed-columns char-size * ed-rows 20 * place
  mouse-pressed hover? and if click-text then
  field-colour rx 6 - ry 2 - rw 12 + rh 4 + box
  focus ed-text = if accent-colour else edge-colour then
  rx 6 - ry 2 - rw 12 + rh 4 + frame
  ed-top @ line-at
  ed-rows 0 do
    i ed-top @ + ed-lines < if dup i draw-line next-line then
  loop drop
  focus ed-text = uptime 500 / 1 and 0= and
  cursor-line ed-top @ - 0 ed-rows within and
  cursor-column ed-left - 0 ed-columns 1+ within and if
    accent-colour
    cursor-column ed-left - char-size * origin-x + 15 +
    cursor-line ed-top @ - 20 * origin-y + 12 +  2 20 box
  then ;

: editor-window ( -- )
  title-text editor-frame window
  focus ed-text = ui-key 0<> and ui-key 27 <> and if
    ed-running? ui-key key-switch <> and if pass-typed else ui-key ed-key then
    0 to ui-key
  then
  current-window top-window = if wheel ?dup if 3 * scroll-text then then
  ed-top ed-lines ed-rows ed-columns char-size * 28 + 10
  ed-rows 20 * 4 + scrollbar
  draw-text-area
  ed-rows 20 *
  s" Save" 10 3 pick 22 + 100 32 button if ed-save then
  s" Run" 120 3 pick 22 + 100 32 button if true to ed-run-next then
  s" Line" 250 3 pick 30 + label
  cursor-line 1+ n>text 330 3 pick 30 + label
  ed-status count 12 3 pick 64 + label
  drop
  ed-run-next if false to ed-run-next ed-run then ;

\ Commands

: show-editor ( -- )
  ed-name c@ if ['] editor-window show-window  ed-text to focus then ;
' show-editor to other-window

\ Without a name, returns to the file that is in the editor.
: edit ( "name" -- )
  parse-name dup if ed-open else
    2drop ed-name c@ 0= abort" which file? type edit and its name"
  then
  ['] forth-window in-desktop @ if drop else open-window then
  show-editor
  in-desktop @ 0= if enter-desktop then ;

: discard ( -- ) \ goes back to what is in the file
  alone ed-name c@ 0= abort" there is nothing in the editor"
  false to ed-changed ed-name count ed-load ;

: edit-as ( "name" -- ) \ continues with the same text under another name
  alone parse-name check-name
  2dup file-exists? abort" that file exists already"
  ed-name place-text  -1 to ed-stamp  ed-touch ;

\ Turning off. The first time, warn about work that would be lost.

-1 value warned                          \ the state of the work at that time
: work-state ( -- n ) program-text nip 32 lshift ed-edits + ;

: may-stop? ( -- flag )
  program-changed? ed-changed or 0= if true exit then
  work-state warned = if true exit then
  work-state to warned
  cr ." Not saved yet:" cr
  program-changed? if
    ."   what you defined at the prompt (use save, or new to drop it)" cr
  then
  ed-changed if ."   the text in the editor, " ed-name count type cr then
  ." Repeat the command to lose this and go on." cr
  false ;

: shutdown ( -- ) may-stop? if (shutdown) then ;
: reboot   ( -- ) may-stop? if (reboot) then ;

public edit discard edit-as shutdown reboot

forth
