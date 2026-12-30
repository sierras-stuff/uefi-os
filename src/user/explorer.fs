\ The file explorer: a window with the files of all disks. The list is in common/ui/file-list.fs.
\
\ The window has a process of its own. What it needs from the kernel are services, which are in
\ kernel/apps/explorer.fs. Only SHOW-EXPLORER runs in the kernel.

default-words file-words internals ui-words internals gui-words internals editor-words internals
part explorer-words
include kernel/apps/explorer.fs

\ What can be done with the selected entry. An error is shown in the window.

: chosen ( -- entry )
  fx-selected fx-count < 0= abort" there is nothing here"  fx-selected fx-entry ;
: chosen-file ( -- path length )
  chosen dup fx-folder? abort" that is a folder"  path-of ;

: (open) ( -- )
  chosen dup fx-folder? if enter-folder exit then
  path-of open-file ;

: find-other ( -- ) \ if no folder of another disk was shown
  fx-other c@ if exit then
  other-disk fx-other place-text
  fx-other c@ 0= abort" there is no other disk that can be changed" ;
: (run) ( -- ) chosen-file run-file ;
: (copy) ( -- )
  chosen-file on-main-disk? 0= if
    s" " in-folder copy-file
    s" copied to " fx-file place-text  main-disk fx-file append-text  fx-file count fx-say
  else
    find-other  fx-other count in-folder copy-file
    s" copied to " fx-file place-text  fx-other count 50 min fx-file append-text
    fx-file count fx-say
  then ;

\ Deleting cannot be undone, so it takes a second key. That is another one, as a key that is held down
\ repeats itself.
: (delete) ( -- )
  chosen-file check-writable
  fx-sure 0= if 2drop true to fx-sure s" Enter deletes it, any other key does not" fx-say exit then
  delete-program refresh  s" deleted" fx-say ;

\ Keys

max-query field: fx-field                \ for a query
: start-query ( -- ) fx-field to focus ;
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
    key-find      of start-query endof
    key-switch    of show-forth endof
  endcase ;
: field-key ( key -- ) \ those that a field has no use for
  case
    key-down      of fx-path to focus endof
    key-switch    of show-forth endof
    drop exit
  endcase  0 to ui-key ;
: send-keys ( -- )
  fx-path key-for? if ui-key fx-key  0 to ui-key exit then
  fx-field key-for? if ui-key field-key then ;

\ The menus

: fx-press ( key -- ) fx-quiet fx-path to focus fx-key ;    \ as if it had been typed
: copy-chosen ( -- ) fx-quiet ['] (copy) try ;
: fx-close    ( -- ) true to closed ;
: show-data   ( -- ) s" data:" go-to ;
: go-data     ( -- ) ['] show-data try ;
: show-shared ( -- ) s" shared:" go-to ;
: go-shared   ( -- ) ['] show-shared try ;
: show-all    ( -- ) s" " go-to ;

items: fx-file-items
  key-enter      presses: Open|Enter
  key-run        presses: Run|Ctrl-R
  ' copy-chosen  runs: Copy
  key-delete     presses: Delete|Del
  ' fx-close     runs: Close
items: fx-go-items
  key-backspace  presses: Up|Backspace
  ' go-data      runs: Data disk
  ' go-shared    runs: Shared folder
  ' go-to-disks  runs: All disks
  key-switch     presses: Forth window|Ctrl-W
items: fx-search-items
  key-find       presses: Find...|Ctrl-F
  ' show-all     runs: Show all files

\ The window: the menus, the field, the list, and a message

bar-height 42 + constant list-top        \ what is above the list
224 90 fx-columns text-width 56 + fx-height list-top + 80 + window: explorer-frame

: draw-menus ( -- )
  explorer-frame window-width @ menu-bar
  s" File" menu if fx-file-items ['] fx-press menu-items then
  s" Go" menu if fx-go-items ['] fx-press menu-items then
  s" Search" menu if fx-search-items ['] fx-press menu-items then ;

false value fx-searched                  \ The field has the query that is shown.
: draw-field ( -- )
  \ When the list shows something else, the old query must not stay there.
  fx-searched fx-query c@ 0= and if fx-field clear-field false to fx-searched then
  s" Find" 14 bar-height 18 + label
  fx-field 14 5 text-width + bar-height 10 + fx-columns 5 - text-width text-field if
    fx-field field-text search-for  fx-query c@ 0<> to fx-searched  fx-path to focus
  then ;

: note-place ( -- ) \ tells the kernel when it is another one
  fx-path count start-path count text=  fx-disks? start-disks? =  and if exit then
  fx-path count start-path place-text  fx-disks? to start-disks?
  fx-path count fx-other count fx-disks? keep-place ;

: explorer-window ( -- )
  fx-title explorer-frame window
  send-keys draw-field
  list-top +to origin-y  focus fx-path = draw-list if fx-path to focus then
  fx-status count 12 fx-height 22 + label  list-top negate +to origin-y
  draw-menus
  fx-open-next if false to fx-open-next ['] (open) try then
  note-place ;

: begin-explorer ( -- )
  fx-init  fx-field clear-field  false to fx-searched
  start-path count fx-path place-text  start-disks? to fx-disks?  refresh ;
: show-explorer ( -- )
  ['] begin-explorer ['] explorer-window open-prepared  fx-path to focus ;
' show-explorer ' execute s" Files" register

export show-explorer
