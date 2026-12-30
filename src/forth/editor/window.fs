\ The keys and the window of an editor. All of this runs in its process, except for NEXT-WINDOW
\ and the end of the file.

false value ed-run-next                  \ run the text after drawing

\ Keys

19 constant key-save  18 constant key-run     \ Ctrl-S and Ctrl-R
 6 constant key-find   7 constant key-find-next  \ Ctrl-F and Ctrl-G

: ed-vertical ( lines -- )
  cursor-line + 0 max ed-lines 1- min ed-goal cursor-to ;

: move-cursor ( key -- moved? )
  true swap case
    key-up        of -1 ed-vertical endof
    key-down      of 1 ed-vertical endof
    key-page-up   of 1 ed-rows - ed-vertical endof
    key-page-down of ed-rows 1- ed-vertical endof
    key-left      of ed-cursor 1- 0 max to ed-cursor set-goal endof
    key-right     of ed-cursor 1+ ed-length min to ed-cursor set-goal endof
    key-home      of ed-cursor line-start to ed-cursor set-goal endof
    key-end       of ed-cursor line-end to ed-cursor set-goal endof
    nip false swap
  endcase ;

\ With Shift, moving selects. Without, Left and Right go to that end of the
\ selection.
: selecting-key ( key -- moved? )
  ed-mark 0< if ed-cursor to ed-mark then  unshifted move-cursor ;
: leave-selection ( key -- moved? )
  selection rot case
    key-left  of drop to ed-cursor true endof
    key-right of nip to ed-cursor true endof
    >r 2drop false r>
  endcase
  dup if select-none set-goal then ;
: moving-key ( key -- moved? )
  dup key-shift and if selecting-key exit then
  selected? if dup leave-selection if drop true exit then then
  move-cursor dup if select-none then ;

: changing-key ( key -- )
  case
    key-backspace of
      backspace-step new-step
      selected? 0= if ed-cursor 1- 0 max to ed-mark then
      remove-selection endof
    key-delete of
      delete-step new-step
      selected? 0= if ed-cursor 1+ ed-length min to ed-mark then
      remove-selection endof
    key-enter of typing-step new-step  key-enter ed-type  end-step endof
    9         of typing-step new-step  s"   " ed-replace endof
    key-cut   of ed-cut endof
    key-delete key-shift + of ed-cut endof
    key-paste of ed-paste endof
    key-undo  of ed-undo endof
    key-redo  of ed-redo endof
    dup printable? if typing-step new-step  dup ed-type then
  endcase
  set-goal ;

\ Ctrl-W goes through all texts and then to the Forth window.
: show-text ( editor -- )
  dup show-window  dup to current-editor  text-focus to focus ;
: next-text ( editor | 0 -- editor | 0 ) \ the one after it, or the first
  dup 0=                                 \ whether we have passed it
  max-editors 0 do
    i nth-editor                         \ editor passed? this
    2dup editor-process @ and if nip nip unloop exit then
    2 pick = or
  loop 2drop 0 ;
\ FOCUS is ours as soon as the window has been drawn, so the process has to set it as well.
: next-window ( -- focus )
  caller-editor dup if next-text then
  ?dup if show-text else show-forth then  focus ;
0 1 service next-window
: leave-editor ( -- ) next-window to focus ;
: ed-key ( key -- )
  case
    key-save   of ed-save endof
    key-run    of true to ed-run-next endof
    key-switch of leave-editor endof
    key-copy   of ed-copy endof
    key-find   of end-step start-finding endof
    key-find-next of find-next endof
    dup moving-key if end-step else dup changing-key then
    show-cursor
  endcase ;

\ Keys in the field for finding that are not for its text
: find-key ( key -- taken? )
  true swap case
    key-enter     of find-next endof
    key-down      of find-next endof
    key-find      of find-next endof
    key-find-next of find-next endof
    key-up        of find-previous endof
    key-escape    of editor-frame to focus endof
    key-save      of ed-save endof
    key-run       of true to ed-run-next endof
    key-switch    of leave-editor endof
    nip false swap
  endcase ;

\ The mouse

: to-mouse ( -- ) \ moves the cursor
  mouse-y ry - line-height / ed-top @ + 0 max ed-lines 1- min
  mouse-x rx - 8 + char-size / ed-left + 0 max
  cursor-to set-goal ;
: click-text ( -- )
  editor-frame to focus  end-step  to-mouse  ed-cursor to ed-mark ;
\ Selects from where the button went down. Outside of the text, this scrolls.
: drag-text ( -- )
  to-mouse  mouse-x mouse-y inside? 0= if show-cursor then ;

\ The window

create ed-title 60 allot
: title-text ( -- text length )
  ed-name c@ if ed-name count 47 min else s" new file" then ed-title place-text
  ed-changed if s"  (changed)" ed-title append-text then  ed-title count ;

\ The columns that are selected, with one more for the end of the line
0 value first-shown                      \ position of column 0
: shown-column ( position -- column ) first-shown - 0 max ed-columns min ;
: draw-selection ( position row -- )
  line-height * origin-y + 12 + >r
  dup ed-left + to first-shown
  dup line-end 1+ selection              \ position end selection-start selection-end
  rot min -rot max                       \ to from
  shown-column swap shown-column         \ columns
  2dup < if
    over - text-width  swap text-width origin-x + 16 +
    selection-colour swap r@ 3 pick line-height box drop
  else 2drop then r> drop ;

: draw-line ( position row -- )
  >r dup ed-left + swap line-end over - 0 max ed-columns min
  swap ed-at swap  16 r> line-height * 14 + label ;

: draw-text-area ( -- )
  16 12 ed-columns text-width ed-height place
  mouse-pressed hover? and if click-text else
    held? text-focus? and if drag-text then
  then
  text-focus? pane
  ed-top @ line-at
  ed-rows 0 do
    i ed-top @ + ed-lines < if
      dup i draw-selection  dup i draw-line  next-line
    then
  loop drop ;
: draw-cursor ( -- )
  cursor-line ed-top @ -  cursor-column ed-left -      \ row column, if it is visible
  over 0 ed-rows within  over 0 ed-columns 1+ within and
  text-focus? and blink? and if
    accent-colour swap text-width origin-x + 15 +
    rot line-height * origin-y + 12 +  2 line-height box
  else 2drop then ;

\ Typing in the field finds at once. Clicking in it begins like Ctrl-F.
: typed-in-field ( key -- )
  find-fresh if
    dup printable? over key-paste = or if find-field clear-field then
    false to find-fresh
  then
  find-typed ;
: draw-find ( -- )
  focus find-field = ui-key 0<> and if
    ui-key dup find-key if drop false to find-fresh else typed-in-field then
    0 to ui-key
  then
  focus >r
  \ A field takes the focus if nothing has it, but that is for the Forth window to do.
  focus 0= if editor-frame to focus then
  find-field 540 ed-height 22 + 516 text-field drop
  focus find-field = if
    r@ find-field <> if start-finding then
  else r@ to focus then  r> drop
  s" Find" 430 ed-height 22 + 100 32 button if find-next then ;

: draw-editor ( -- )
  title-text editor-frame window
  editor-frame key-for? if
    ed-running? if pass-typed then
    ui-key ?dup if ed-key then
    0 to ui-key
  then
  wheel-here ?dup if 3 * scroll-text then
  ed-top ed-lines ed-rows ed-columns text-width 28 + 10 ed-height 4 + scrollbar
  draw-text-area draw-cursor
  s" Save" 10 ed-height 22 + 100 32 button if ed-save then
  s" Run" 120 ed-height 22 + 100 32 button if true to ed-run-next then
  draw-find
  s" Line" 250 ed-height 30 + label
  cursor-line 1+ n>text 330 ed-height 30 + label
  ed-status count 12 ed-height 64 + label
  ed-run-next if false to ed-run-next ed-run then ;

\ The window, in the kernel

: used? ( editor -- flag ) \ whether it gets the keys
  focus over text-focus =  focus rot find-focus = or ;
0 value close-editor                     \ a word that gets the editor whose x was clicked
: draw-window ( n -- )
  nth-editor dup used? if dup to current-editor then
  dup text-focus focus = if true to copies then
  >r ['] draw-editor
  ed-separate if r@ process-of draw-in-process else execute then
  closed if false to closed r@ close-editor execute then  r> drop ;
' draw-window to draw-editor-window
