\ The keys and the window of the editor.

false value ed-run-next                  \ run the text after drawing

180 200 ed-columns char-size * 56 + ed-rows 20 * 126 + window: editor-frame

\ Keys

19 constant key-save  18 constant key-run     \ Ctrl-S and Ctrl-R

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
    dup 32 127 within if typing-step new-step  dup ed-type then
  endcase
  set-goal ;

: ed-key ( key -- )
  case
    key-save   of ed-save endof
    key-run    of true to ed-run-next endof
    key-switch of show-forth endof
    key-copy   of ed-copy endof
    dup moving-key if end-step else dup changing-key then
    show-cursor
  endcase ;

\ The mouse

: to-mouse ( -- ) \ moves the cursor
  mouse-y ry - 20 / ed-top @ + 0 max ed-lines 1- min
  mouse-x rx - 8 + char-size / ed-left + 0 max
  cursor-to set-goal ;
: click-text ( -- )
  ed-text to focus  end-step  to-mouse  ed-cursor to ed-mark ;
\ Selects from where the button went down. Outside of the text, this scrolls.
: drag-text ( -- )
  to-mouse  mouse-x mouse-y inside? 0= if show-cursor then ;

\ The window

create ed-title 60 allot
: title-text ( -- text length )
  ed-name c@ if ed-name count 47 min else s" new file" then ed-title place-text
  ed-changed if
    s"  (changed)" ed-title count + swap move  ed-title c@ 10 + ed-title c!
  then ed-title count ;

\ The columns that are selected, with one more for the end of the line
0 value first-shown                      \ position of column 0
: shown-column ( position -- column ) first-shown - 0 max ed-columns min ;
: draw-selection ( position row -- )
  20 * origin-y + 12 + >r
  dup ed-left + to first-shown
  dup line-end 1+ selection              \ position end selection-start selection-end
  rot min -rot max                       \ to from
  shown-column swap shown-column         \ columns
  2dup < if
    over - char-size *  swap char-size * origin-x + 16 +
    selection-colour swap r@ 3 pick 20 box drop
  else 2drop then r> drop ;

: draw-line ( position row -- )
  >r dup ed-left + swap line-end over - 0 max ed-columns min
  swap ed-at swap  16 r> 20 * 14 + label ;

: draw-text-area ( -- )
  16 12 ed-columns char-size * ed-rows 20 * place
  mouse-pressed hover? and if click-text else
    held? focus ed-text = and if drag-text then
  then
  field-colour rx 6 - ry 2 - rw 12 + rh 4 + box
  focus ed-text = if accent-colour else edge-colour then
  rx 6 - ry 2 - rw 12 + rh 4 + frame
  ed-top @ line-at
  ed-rows 0 do
    i ed-top @ + ed-lines < if
      dup i draw-selection  dup i draw-line  next-line
    then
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
  focus ed-text = if true to copies then
  focus ed-text = ui-key 0<> and ui-key 27 <> and if
    ed-running? if pass-typed then
    ui-key ?dup if ed-key then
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
