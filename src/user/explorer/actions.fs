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
