\ The file explorer: a window with the files of all disks. The list is in gui/file-list.fs.

default-words file-words internals ui-words internals gui-words internals editor-words internals
part explorer-words

\ What can be done with the selected entry. An error is shown in the window.

: chosen ( -- entry )
  fx-selected fx-count < 0= abort" there is nothing here"  fx-selected fx-entry ;
: chosen-file ( -- path length )
  chosen dup fx-folder? abort" that is a folder"  path-of ;

: (open) ( -- )
  chosen dup fx-folder? if enter-folder exit then
  path-of open-text show-editor ;

\ Types the command to load the file, so that it can be seen and repeated.
create fx-command max-line allot
: (run) ( -- )
  busy? abort" a command is still running"
  chosen-file dup 8 + max-line > abort" that name is too long"
  s" load " fx-command place-text  [char] " fx-command append-char
  fx-command append-text  [char] " fx-command append-char
  show-forth fx-command count enter-line ;

: find-other ( -- ) \ the first other disk that can be changed, if no folder was shown
  fx-other c@ if exit then
  find-volumes volume-count 0 ?do
    i disk-name  volume-drive @ drive-writable? on-shared? 0= and if
      fx-other place-text  [char] : fx-other append-char  leave
    else 2drop then
  loop fx-other c@ 0= abort" there is no other disk that can be changed" ;
: (copy) ( -- )
  chosen-file in-shared? 0= if
    s" " in-folder copy-file  s" copied to shared:" fx-say
  else
    find-other  fx-other count in-folder copy-file
    s" copied to " fx-file place-text  fx-other count 50 min fx-file append-text
    fx-file count fx-say
  then ;

\ Deleting takes two clicks, as it cannot be undone.
: (delete) ( -- )
  chosen-file check-writable
  fx-sure 0= if 2drop true to fx-sure s" click again to delete it" fx-say exit then
  delete-program refresh  s" deleted" fx-say ;

\ Keys

: fx-key ( key -- )
  fx-quiet  dup list-key if drop exit then
  case
    key-home      of 0 fx-select endof
    key-end       of fx-count fx-select endof
    key-enter     of ['] (open) try endof
    key-backspace of go-up endof
    key-switch    of show-forth endof
  endcase ;

\ The window

224 90 fx-columns text-width 56 + fx-height 126 + window: explorer-frame

: draw-buttons ( -- )
  s" Up"      10 fx-height 22 +  80 32 button if go-up then
  s" Open"   100 fx-height 22 + 100 32 button if true to fx-open-next then
  s" Run"    210 fx-height 22 +  80 32 button if ['] (run) try then
  s" Copy"   300 fx-height 22 + 100 32 button if ['] (copy) try then
  fx-sure if s" Sure?" else s" Delete" then
  410 fx-height 22 + 120 32 button if ['] (delete) try then ;

: explorer-window ( -- )
  fx-title explorer-frame window
  fx-path key-for? if ui-key fx-key  0 to ui-key then
  focus fx-path = draw-list if fx-path to focus then  draw-buttons
  fx-status count 12 fx-height 64 + label
  fx-open-next if false to fx-open-next ['] (open) try then ;

: show-explorer ( -- )
  refresh  ['] explorer-window show-window  fx-path to focus ;
' show-explorer ' execute s" Files" register

export show-explorer
