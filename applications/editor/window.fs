\ The window of an editor, with its menus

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
  doc-name c@ if doc-name count 47 min else s" new file" then ed-title place-text
  doc-changed if s"  (changed)" ed-title append-text then  ed-title count ;

\ The columns that are selected, with one more for the end of the line
0 value first-shown                      \ position of column 0
: shown-column ( position -- column ) first-shown - 0 max ed-columns min ;
: draw-selection { position row | start end -- }
  position ed-left + to first-shown
  selection  position line-end 1+ min shown-column to end  position max shown-column to start
  start end < if
    selection-colour  start text-width origin-x + 16 +  row line-height * origin-y + text-y +
    end start - text-width line-height box
  then ;

: draw-line { position row | start -- }
  position ed-left + to start
  start ed-at  position line-end start - 0 max ed-columns min
  16  row line-height * text-y 2 + +  label ;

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
: draw-cursor { | row column -- }
  cursor-line ed-top @ - to row  cursor-column ed-left - to column
  row 0 ed-rows within  column 0 ed-columns 1+ within and  text-focus? and blink? and if
    accent-colour  column text-width origin-x + 15 +  row line-height * origin-y + text-y +
    2 line-height box
  then ;

\ What the menus do

: ed-press ( key -- ) editor-frame to focus ed-key ;   \ as if it had been typed
: ed-new ( -- ) s" Editor" ['] start-application catch if 2drop say-error then ;
: select-all ( -- ) end-step  0 to ed-mark  ed-length to ed-cursor  set-goal ;
: start-line ( -- ) line-dialog open-ed-dialog  line-field clear-field  line-field to focus ;

: ed-close ( -- ) true to closed ;

items: file-items
  ' ed-new      runs: New
  key-open      presses: Open...|Ctrl-O
  key-save      presses: Save|Ctrl-S
  ' name-dialog-here runs: Save as...
  key-run       presses: Run|Ctrl-R
  ' ed-close    runs: Close
items: edit-items
  key-undo      presses: Undo|Ctrl-Z
  key-redo      presses: Redo|Ctrl-Y
  key-cut       presses: Cut|Ctrl-X
  key-copy      presses: Copy|Ctrl-C
  key-paste     presses: Paste|Ctrl-V
  ' select-all  runs: Select all
items: search-items
  key-find      presses: Find...|Ctrl-F
  key-find-next presses: Next|Ctrl-G
  ' find-previous runs: Previous
  key-replace   presses: Replace...|Ctrl-K
  ' start-line  runs: Go to line...
: draw-menus ( -- )
  editor-frame window-width @ menu-bar
  s" File" menu if file-items ['] ed-press menu-items then
  s" Edit" menu if edit-items ['] ed-press menu-items then
  s" Search" menu if search-items ['] ed-press menu-items then ;

: draw-bottom ( -- ) \ the line, and a message
  s" Line" 12 text-y ed-height + 14 + label
  cursor-line 1+ n>text 92 text-y ed-height + 14 + label
  doc-status count editor-frame window-width @ 240 - char-size / min  220 text-y ed-height + 14 + label ;

\ The text gets what the size of the window leaves. The cursor stays visible when that changes.
: fit-editor ( -- )
  480 260 editor-frame resizable
  editor-frame window-width @ 56 - char-size /  editor-frame window-height @ text-y - 72 - line-height /  { columns rows }
  columns ed-columns <> rows ed-rows <> or if
    columns to ed-columns  rows to ed-rows  show-cursor  0 scroll-text
  then ;

: draw-editor ( -- )
  fit-editor  title-text editor-frame window
  editor-frame key-for? if
    own-text-runs? if editor-frame pass-typed then
    ui-key ?dup if ed-key then
    0 to ui-key
  then
  dialog-keys
  wheel-here ?dup if 3 * scroll-text then
  ed-top ed-lines ed-rows ed-columns text-width 28 + text-y 2 - ed-height 4 + scrollbar
  draw-text-area draw-cursor draw-bottom draw-menus
  draw-ed-dialog tell-state
  \ The desktop raises the window that was pressed. An editor can have two.
  press-window dialog-place = if dialog-place else editor-frame then to current-window
  ed-run-next if false to ed-run-next ed-run then ;

\ ---- What the application file names

: show-editor ( -- )
  ed-init  editor-frame begin-document
  editor-frame copies-at  ['] draw-editor draw-with  editor-frame to focus ;
: open-text ( name length -- ) doc-open  editor-frame to focus ;

export show-editor open-text
