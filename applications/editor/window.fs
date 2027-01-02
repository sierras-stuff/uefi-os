\ The window of an editor, with its menus

\ The mouse

: to-mouse ( -- ) \ moves the cursor
  mouse-y ry - line-height / ed-top @ + 0 max text-rows 1- min
  mouse-x rx - 8 + char-size / ed-margin - 0 max
  to-row set-goal ;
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

: text-x ( -- n ) ed-margin text-width 16 + ;
: row-y ( n -- y ) ed-top @ - line-height * text-y + ;
\ What is selected of a row, with one more column for the end of a line
: draw-selection { n | position start end -- }
  n nth-row row-start @ to position
  selection  n row-end 1+ min position - ed-columns min to end  position max position - to start
  start end < if
    selection-colour  start text-width origin-x + text-x +  n row-y origin-y +
    end start - text-width line-height box
  then ;
: draw-number { n | line text size -- } \ at the first row of each line, and clearer at the line with the cursor
  n line-begins? 0= if exit then
  n nth-row row-line @ to line  line 1+ n>text to size to text
  text size  line cursor-line = if text-colour else text-colour field-colour 50 mix-colours then
  ed-margin 1- size - text-width 16 + origin-x +  n row-y 2 + origin-y +  draw-text ;
: draw-row { n | start -- }
  n nth-row row-start @ to start
  start ed-at  n row-end start - ed-columns min  text-x  n row-y 2 +  label ;

: draw-text-area ( -- )
  16 text-y ed-columns ed-margin + text-width ed-height place
  mouse-pressed hover? and if click-text else
    held? text-focus? and if drag-text then
  then
  text-focus? pane
  text-rows ed-top @ ed-rows + min  ed-top @ ?do i draw-selection  i draw-number  i draw-row loop ;
: draw-cursor { | row column -- }
  cursor-row to row  row-column ed-columns min to column
  row ed-top @ - 0 ed-rows within  text-focus? and blink? and if
    accent-colour  column text-width origin-x + text-x + 1-  row row-y origin-y +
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

create cursor-text 32 allot
: cursor-place ( -- text length ) \ "line:column", both from 1
  cursor-line 1+ n>text cursor-text place-text  s" :" cursor-text append-text
  cursor-column 1+ n>text cursor-text append-text  cursor-text count ;
: draw-bottom { | y -- } \ a message, and the place of the cursor at the right
  text-y ed-height + 14 + to y
  doc-status count editor-frame window-width @ 220 - char-size / min  12 y label
  cursor-place  editor-frame window-width @ 28 - over text-width -  y label ;

\ The text gets what the size of the window leaves. The cursor stays visible when that changes.
: fit-editor ( -- )
  480 260 editor-frame resizable
  ed-lines n>text nip 3 max 1+ to ed-margin
  editor-frame window-width @ 56 - char-size / ed-margin -  editor-frame window-height @ text-y - 72 - line-height /
  { columns visible | first -- }
  columns ed-columns <> visible ed-rows <> or if
    \ With another width, the same text stays at the top.
    text-rows drop  ed-top @ nth-row row-start @ to first
    columns to ed-columns  visible to ed-rows  first row-at ed-top !  show-cursor  0 scroll-text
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
  ed-top text-rows ed-rows ed-columns ed-margin + text-width 28 + text-y 2 - ed-height 4 + scrollbar
  draw-text-area draw-cursor draw-bottom draw-menus
  draw-ed-dialog tell-state
  \ The desktop raises the window that was pressed. An editor can have two.
  press-window dialog-place = if dialog-place else editor-frame then to current-window
  ed-run-next if false to ed-run-next ed-run then ;

\ ---- What the application file names

: show-editor ( -- )
  ed-init  begin-document
  editor-frame copies-at  ['] draw-editor draw-with  editor-frame to focus ;
: open-text ( name length -- ) doc-open  editor-frame to focus ;

export show-editor open-text
