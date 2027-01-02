\ Keys

: fx-key ( key -- ) \ for the list
  fx-sure over key-enter = and if drop ['] (delete) try exit then
  fx-quiet  dup list-key if drop exit then
  case
    key-home      of 0 fx-select endof
    key-end       of fx-count fx-select endof
    key-enter     of true to fx-open-next endof
    key-run       of ['] (run) try endof
    key-delete    of ['] (delete) try endof
    key-backspace of go-up endof
    key-find      of start-finding endof
    key-switch    of next-window endof
  endcase ;
: in-dialog? ( -- flag ) \ whether a field of the open one has the focus
  fx-dialog 0<>  focus fx-field =  focus at-name = or  focus at-value = or  and ;
: send-keys ( -- )
  ui-key key-escape =  fx-dialog 0<> and  focus fx-path = in-dialog? or and if
    close-fx-dialog  0 to ui-key  exit
  then
  fx-path key-for? if ui-key fx-key  0 to ui-key exit then
  in-dialog? if ui-key fx-dialog-keys execute then ;

\ The menus

: fx-press ( key -- ) fx-quiet fx-path to focus fx-key ;    \ as if it had been typed
: show-bytes  ( -- ) fx-quiet ['] (open-bytes) try ;
: copy-chosen ( -- ) fx-quiet ['] (copy) try ;
: edit-chosen ( -- ) fx-quiet ['] open-attributes try ;
: fx-close    ( -- ) true to closed ;
: show-data   ( -- ) s" data:" go-to ;
: go-data     ( -- ) ['] show-data try ;
: show-shared ( -- ) s" shared:" go-to ;
: go-shared   ( -- ) ['] show-shared try ;
: show-all    ( -- ) s" " go-to ;

items: fx-file-items
  key-enter      presses: Open|Enter
  ' show-bytes   runs: Open as bytes
  key-run        presses: Run|Ctrl-R
  ' copy-chosen  runs: Copy
  ' edit-chosen  runs: Attributes...
  key-delete     presses: Delete|Del
  ' fx-close     runs: Close
items: fx-go-items
  key-backspace  presses: Up|Backspace
  ' go-data      runs: Data disk
  ' go-shared    runs: Shared folder
  ' go-to-disks  runs: All disks
  key-switch     presses: Next window|Ctrl-W
items: fx-search-items
  key-find       presses: Find...|Ctrl-F
  ' show-all     runs: Show all files

\ The window: the menus, the list, and a message

: draw-menus ( -- )
  explorer-frame window-width @ menu-bar
  s" File" menu if fx-file-items ['] fx-press menu-items then
  s" Go" menu if fx-go-items ['] fx-press menu-items then
  s" Search" menu if fx-search-items ['] fx-press menu-items then ;

\ A new process shows the same folder as the last one. That one has left a note: whether it was the list of all
\ disks, the folder, and the last one of another disk, each text with its length in front.
max-path 2* 3 + constant place-size
create fx-place place-size allot         \ the note
create new-place place-size allot
: second-text ( place -- address ) 1+ dup c@ + 1+ ;
: note-place ( -- )
  new-place place-size erase
  fx-disks? 1 and new-place c!  fx-path count new-place 1+ place-text  fx-other count new-place second-text place-text
  new-place place-size fx-place place-size text= if exit then
  new-place fx-place place-size move  fx-place place-size s" Files" keep-note ;
: find-place ( -- )
  fx-place place-size erase  s" Files" note place-size min fx-place swap move
  fx-place c@ 0<> to fx-disks?  fx-place 1+ count fx-path place-text  fx-place second-text count fx-other place-text ;

: fit-explorer ( -- ) \ The list gets what the size of the window leaves.
  480 260 explorer-frame resizable
  explorer-frame window-width @ 56 - char-size /  explorer-frame window-height @ bar-height - 80 - line-height /
  { columns rows }
  columns fx-columns <> rows fx-rows <> or if columns to fx-columns  rows to fx-rows  fx-selected fx-select then ;
: explorer-window ( -- )
  fit-explorer  fx-title explorer-frame window  send-keys
  bar-height +to origin-y  focus fx-path = draw-list if fx-path to focus then
  fx-dialog 0= if fx-status count fx-columns min 12 fx-height 22 + label then  bar-height negate +to origin-y
  draw-menus
  fx-open-next if false to fx-open-next ['] (open) try then
  note-place  draw-fx-dialog ;

: begin-explorer ( -- )
  fx-init  0 to fx-dialog
  find-place refresh ;
: show-explorer ( -- ) begin-explorer  ['] explorer-window draw-with  fx-path to focus ;

export show-explorer
