\ The window of an editor, with its menus. All of this runs in its process, except for the end
\ of the file.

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
  line-height * origin-y + text-y + >r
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
  swap ed-at swap  16 r> line-height * text-y 2 + + label ;

: draw-text-area ( -- )
  16 text-y ed-columns text-width ed-height place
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
    rot line-height * origin-y + text-y +  2 line-height box
  else 2drop then ;

\ What the menus do

: ed-press ( key -- ) editor-frame to focus ed-key ;   \ as if it had been typed
: ed-new ( -- ) ['] new-window catch if say-error else to focus then ;
: select-all ( -- ) end-step  0 to ed-mark  ed-length to ed-cursor  set-goal ;
: start-line ( -- ) line-dialog open-ed-dialog  line-field clear-field  line-field to focus ;

: file-items ( -- )
  s" New" s" " menu-item if ed-new then
  s" Open..." s" Ctrl-O" menu-item if key-open ed-press then
  s" Save" s" Ctrl-S" menu-item if key-save ed-press then
  s" Save as..." s" " menu-item if job-save-as file-job then
  s" Run" s" Ctrl-R" menu-item if key-run ed-press then
  s" Close" s" " menu-item if true to closed then ;
: edit-items ( -- )
  s" Undo" s" Ctrl-Z" menu-item if key-undo ed-press then
  s" Redo" s" Ctrl-Y" menu-item if key-redo ed-press then
  s" Cut" s" Ctrl-X" menu-item if key-cut ed-press then
  s" Copy" s" Ctrl-C" menu-item if key-copy ed-press then
  s" Paste" s" Ctrl-V" menu-item if key-paste ed-press then
  s" Select all" s" " menu-item if select-all then ;
: search-items ( -- )
  s" Find..." s" Ctrl-F" menu-item if key-find ed-press then
  s" Next" s" Ctrl-G" menu-item if key-find-next ed-press then
  s" Previous" s" " menu-item if find-previous then
  s" Replace..." s" Ctrl-K" menu-item if key-replace ed-press then
  s" Go to line..." s" " menu-item if start-line then ;
: draw-menus ( -- )
  editor-frame window-width @ menu-bar
  s" File" menu if file-items then
  s" Edit" menu if edit-items then
  s" Search" menu if search-items then ;

: draw-tools ( -- )
  s" New" 10 36 80 32 button if ed-new then
  s" Open" 100 36 100 32 button if job-open file-job then
  s" Save" 210 36 100 32 button if ed-save then
  s" Run" 320 36 80 32 button if true to ed-run-next then ;
: draw-bottom ( -- ) \ the line, and a message
  s" Line" 12 text-y ed-height + 14 + label
  cursor-line 1+ n>text 92 text-y ed-height + 14 + label
  ed-status count 220 text-y ed-height + 14 + label ;

: draw-editor ( -- )
  title-text editor-frame window
  editor-frame key-for? if
    ed-running? if pass-typed then
    ui-key ?dup if ed-key then
    0 to ui-key
  then
  dialog-keys
  wheel-here ?dup if 3 * scroll-text then
  ed-top ed-lines ed-rows ed-columns text-width 28 + text-y 2 - ed-height 4 + scrollbar
  draw-text-area draw-cursor draw-tools draw-bottom draw-menus
  draw-ed-dialog
  \ The desktop raises the window that was pressed. Ours has two.
  press-window dialog-place = if dialog-place else editor-frame then to current-window
  ed-run-next if false to ed-run-next ed-run then ;

\ The window, in the kernel

0 value close-editor                     \ a word that gets the editor whose x was clicked
: draw-window ( n -- )
  nth-editor dup used? if dup to current-editor then
  dup text-focus focus = if true to copies then
  >r ['] draw-editor
  ed-separate if r@ process-of draw-in-process else execute then
  closed if false to closed r@ close-editor execute then  r> drop ;
' draw-window to draw-editor-window
