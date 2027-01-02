\ What can be done with the selected entry. An error is shown in the window.

: chosen ( -- entry )
  fx-selected fx-count < 0= abort" there is nothing here"  fx-selected fx-entry ;
: chosen-file ( -- path length )
  chosen dup fx-folder? abort" that is a folder"  path-of ;

: (open-bytes) ( -- ) chosen-file s" Hex editor" open-with ;
: (open) ( -- )
  chosen dup fx-folder? if enter-folder exit then
  path-of 2dup application-for dup 0= if 2drop s" Editor" then  open-with ;

create disk-text 64 allot
memory: disk-entries
: other-disk ( -- path length ) \ the first other disk that can be changed, or an empty text
  { | name }
  0 to name
  disk-entries read-disks 0 ?do
    name 0= if
      i fx-entry-size * disk-entries memory-at @ + fx-name disk-text place-text  [char] : disk-text append-char
      disk-text count plain-name nip if disk-text count can-change? if true to name then then
    then
  loop
  name if disk-text count else s" " then ;
: find-other ( -- ) \ if no folder of another disk was shown
  fx-other c@ if exit then
  other-disk fx-other place-text
  fx-other c@ 0= abort" there is no other disk that can be changed" ;
\ Types the command to load the file, so that it can be seen and repeated.
create fx-command max-path 8 + allot
: (run) ( -- )
  chosen-file 2dup [char] " scan nip abort" a name cannot have quotes"
  s" load " fx-command place-text  [char] " fx-command append-char
  fx-command append-text  [char] " fx-command append-char
  fx-command count enter-line show-forth ;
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
  fx-sure 0= if 2drop true to fx-sure s" Enter deletes the file, other keys do not" fx-say exit then
  delete-file refresh  s" deleted" fx-say ;
