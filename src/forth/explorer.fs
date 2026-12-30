\ The file explorer: a window with the files of all disks. The list is in gui/file-list.fs.
\
\ The window has a process of its own. What it needs from the kernel are services.

default-words file-words internals ui-words internals gui-words internals editor-words internals
part explorer-words

\ ---- What the kernel does for it

: open-file ( path length -- ) open-text show-editor ;
: open-file-for ( path length -- ) borrow open-file ;
2 0 ' open-file-for service-by open-file

\ Types the command to load the file, so that it can be seen and repeated.
create fx-command max-line allot
: run-file ( path length -- )
  busy? abort" a command is still running"
  dup 8 + max-line > abort" that name is too long"
  2dup [char] " scan nip abort" a name cannot have quotes"
  s" load " fx-command place-text  [char] " fx-command append-char
  fx-command append-text  [char] " fx-command append-char
  show-forth fx-command count enter-line ;
: run-file-for ( path length -- ) borrow run-file ;
2 0 ' run-file-for service-by run-file
0 0 service show-forth

: other-disk ( -- path length ) \ the first other disk that can be changed, or an empty text
  alone find-volumes volume-count 0 ?do
    i disk-name  volume-drive @ drive-writable? on-shared? 0= and if
      fx-command place-text  [char] : fx-command append-char  fx-command count unloop exit
    then 2drop
  loop s" " ;
: other-disk-for ( -- path length ) other-disk answer ;
0 2 ' other-disk-for service-by other-disk

\ A new process begins with a copy of these, so it shows the same folder as the last one.
create start-path max-path 1+ allot  0 start-path c!
false value start-disks?
: keep-place ( path length other length disks? -- )
  to start-disks?  max-path min fx-other place-text  max-path min start-path place-text ;
: keep-place-for ( path length other length disks? -- ) >r borrow 2swap borrow 2swap r> keep-place ;
5 0 ' keep-place-for service-by keep-place

\ ---- The window, in the process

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

: note-place ( -- ) \ tells the kernel when it is another one
  fx-path count start-path count text=  fx-disks? start-disks? =  and if exit then
  fx-path count start-path place-text  fx-disks? to start-disks?
  fx-path count fx-other count fx-disks? keep-place ;

: explorer-window ( -- )
  fx-title explorer-frame window
  fx-path key-for? if ui-key fx-key  0 to ui-key then
  focus fx-path = draw-list if fx-path to focus then  draw-buttons
  fx-status count 12 fx-height 64 + label
  fx-open-next if false to fx-open-next ['] (open) try then
  note-place ;

: begin-explorer ( -- )
  fx-init  start-path count fx-path place-text  start-disks? to fx-disks?  refresh ;
: show-explorer ( -- )
  ['] begin-explorer ['] explorer-window open-prepared  fx-path to focus ;
' show-explorer ' execute s" Files" register

export show-explorer
