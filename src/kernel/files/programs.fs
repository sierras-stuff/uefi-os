\ Saving programs in files, and loading them. PROGRAM-TEXT holds the lines entered so far
\ that define something.

create current-file max-path 1+ allot    \ what the program was saved as
0 current-file c!
-1 value current-stamp                   \ FILE-STAMP of that
0 value saved-length                     \ how much of the program is in files

: current! ( name length -- )
  2dup current-file place-text file-stamp to current-stamp ;
: current? ( name length -- flag ) current-file count text= ;

: program ( -- ) cr program-text type ;
\ A new program starts with the wordlists that are available after the system has started.
\ Going there is no reason to have the line NEW in the program.
: new ( -- )
  definition-changes @ default-words definition-changes !
  clear-program 0 current-file c! 0 to saved-length ;
: program-changed? ( -- flag ) program-text nip saved-length <> ;

\ The name is of no use after the file has been deleted, whoever did that.
: current-name ( -- name length ) \ or an empty one
  current-file c@ if current-file count file-exists? 0= if 0 current-file c! then then  current-file count ;
\ Without a name, saves to the same file as before.
: save-program ( name length -- )
  alone dup 0= if 2drop current-name then
  check-name check-writable { name length | stamp }
  program-text nip 0= abort" there is no program to save"
  name length file-stamp to stamp
  stamp -1 <> if
    name length current? 0=
    abort" that file exists already; load or delete it first"
    stamp current-stamp <>
    abort" that file was changed elsewhere; use another name"
  then
  program-text name length write-file
  program-text nip to saved-length
  name length current! ." saved " program-text nip . ." bytes" ;
: save ( "name" -- ) file-name save-program ;

: delete ( "name" -- ) file-name check-name delete-file ;

\ Files may load other files. Only the outermost becomes part of the program,
\ because it contains the commands that load the others.
: load-file ( name length -- )
  read-file  loading @ { text size inside? | error }
  true loading !  text size ['] evaluate catch to error  inside? loading !
  error 0= inside? 0= and if text size add-to-program then
  text size free-file  error throw ;

false value all-saved                    \ before loading
: load ( "name" -- )
  file-name check-name
  this-task first-task <> if load-file exit then   \ not a part of the program
  2dup current!
  program-changed? 0= to all-saved
  ['] load-file catch ?dup if 0 current-file c! throw then
  all-saved if program-text nip to saved-length then ;

\ Runs the file called "startup", if there is one, when the system starts.
: with-server ( path length -- text length true | false )
  2dup file-exists? if read-file true else 2drop false then ;
: run-startup ( -- )
  ['] with-server to reads-part          \ for INCLUDE; the kernel reads no more FAT disks from here on
  data-drive 0< if shared-volume? 0= if exit then then
  \ A disk that is damaged must not keep the system from starting.
  s" startup" ['] file-exists? catch if 2drop false then 0= if exit then
  true loading ! s" startup" ['] load-file catch false loading !
  if 2drop ." The file startup did not finish." cr then ;

export program new save delete load run-startup
