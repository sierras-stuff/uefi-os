\ Files on the disk, and saving programs in them.
\
\ Sector 0 has the signature of the disk. Sectors 1 to 16 are the directory:
\ 128 entries of 64 bytes. The rest is for the files. Each occupies consecutive
\ sectors. A directory entry consists of:
\    0  length of the name in one byte, or 0 if the entry is free; then the name
\   48  first sector (32 bits)
\   52  size in bytes (32 bits)
\   56  checksum of the contents (32 bits)

wordlist file-words

128 constant max-files
64 constant entry-size
47 constant max-name
17 constant first-data-sector
create directory max-files entry-size * allot

: entry        ( n -- entry ) entry-size * directory + ;
: entry-name   ( entry -- text length ) count ;
: entry-start  ( entry -- address ) 48 + ;
: entry-bytes  ( entry -- address ) 52 + ;
: entry-check  ( entry -- address ) 56 + ;
: sectors      ( bytes -- n ) 511 + 512 / ;
: entry-end    ( entry -- sector )
  dup entry-start l@ swap entry-bytes l@ sectors + ;

\ Every operation starts by reading the directory, so that a failed one cannot
\ leave wrong information in memory. The words for everyone begin with ALONE, as
\ other tasks use the same variables.
: read-directory ( -- )
  disk-size 0= abort" there is no disk"
  directory max-files entry-size * 1 disk-read ;

\ Writes only the sector that contains the entry. A disk writes a sector either
\ completely or not at all, so losing power cannot damage the directory.
: write-entry ( entry -- )
  directory - 512 /  dup 512 * directory +  512 rot 1+ disk-write ;

: check-name ( name length -- name length )
  dup 1 max-name 1+ within 0= abort" a file needs a name of 1 to 47 characters" ;

: find-entry ( name length -- entry | 0 )
  max-files 0 do
    2dup i entry entry-name text= if 2drop i entry unloop exit then
  loop 2drop 0 ;

: free-entry ( -- entry )
  max-files 0 do i entry c@ 0= if i entry unloop exit then loop
  true abort" there are too many files" ;

\ Free space: try the first place, and move past any file that is in the way.
variable place-start  variable place-size

: in-the-way ( -- end | 0 )
  max-files 0 do
    i entry c@ if
      i entry entry-end place-start @ >
      i entry entry-start l@ place-start @ place-size @ + < and
      if i entry entry-end unloop exit then
    then
  loop 0 ;

: find-place ( sectors -- sector )
  place-size !  first-data-sector place-start !
  begin in-the-way ?dup while place-start ! repeat
  place-start @ place-size @ + disk-size > abort" the disk is full"
  place-start @ ;

\ A new version goes to a different place than the old one, which stays valid
\ until the directory entry is replaced.
0 value new-text  0 value new-bytes  0 value new-entry  0 value new-start
: write-file ( text length name length -- )
  alone
  check-name read-directory
  2dup find-entry ?dup 0= if free-entry then to new-entry
  2swap to new-bytes to new-text
  new-bytes 0< abort" a file cannot have a negative size"
  new-bytes sectors find-place to new-start
  new-text new-bytes new-start disk-write
  new-entry entry-size erase
  dup new-entry c!  new-entry 1+ swap move
  new-start new-entry entry-start l!
  new-bytes new-entry entry-bytes l!
  new-text new-bytes checksum new-entry entry-check l!
  new-entry write-entry ;

: existing ( name length -- entry )
  check-name read-directory
  find-entry dup 0= abort" there is no file of that name" ;

: file-exists? ( name length -- flag )
  alone check-name read-directory find-entry 0<> ;

\ Changes when the contents of the file do. -1 if there is no such file.
: file-stamp ( name length -- n )
  alone check-name read-directory
  find-entry dup if entry-check l@ else drop -1 then ;

: file-pages ( bytes -- n ) 4095 + 4096 / 1 max ;

\ Returns the contents in memory that FREE-FILE gives back.
: read-file ( name length -- text length )
  alone existing dup entry-bytes l@                  \ entry bytes
  dup file-pages pages dup 0= abort" there is not enough memory"
  swap                                         \ entry text bytes
  2dup 4 pick entry-start l@ disk-read
  2dup checksum 3 pick entry-check l@ <> if
    file-pages free-pages true abort" the file is damaged"
  then rot drop ;
: free-file ( text length -- ) file-pages free-pages ;

: delete-file ( name length -- )
  alone existing dup entry-size erase write-entry ;

\ Commands. PROGRAM-TEXT holds the lines entered so far that define something.

create current-file max-name 1+ allot    \ what the program was saved as
0 current-file c!
-1 value current-stamp                   \ FILE-STAMP of that
0 value saved-length                     \ how much of the program is in files

: current! ( name length -- )
  2dup current-file place-text file-stamp to current-stamp ;
: current? ( name length -- flag ) current-file count text= ;

: files ( -- )
  alone read-directory cr
  max-files 0 do
    i entry c@ if
      i entry entry-bytes l@ 8 .r space i entry entry-name type cr
    then
  loop ;

: view    ( "name" -- ) parse-name read-file cr 2dup type free-file ;
: program ( -- ) cr program-text type ;
\ A new program starts in the outermost wordlist, as it will when it is loaded.
\ Going there is no reason to have the line NEW in the program.
: new ( -- )
  definition-changes @ forth definition-changes !
  clear-program 0 current-file c! 0 to saved-length ;
: program-changed? ( -- flag ) program-text nip saved-length <> ;

\ Without a name, saves to the same file as before.
: save ( "name" -- )
  alone parse-name dup 0= if 2drop current-file count then check-name
  program-text nip 0= abort" there is no program to save"
  2dup file-stamp dup -1 <> if
    >r 2dup current? 0=
    abort" that file exists already; load or delete it first"
    r@ current-stamp <>
    abort" that file was changed elsewhere; use another name"
    r>
  then drop
  2dup program-text 2swap write-file
  program-text nip to saved-length
  current! ." saved " program-text nip . ." bytes" ;

: delete ( "name" -- )
  parse-name 2dup delete-file  current? if 0 current-file c! then ;

\ Files may load other files. Only the outermost becomes part of the program,
\ because it contains the commands that load the others.
: load-file ( name length -- )
  read-file 2dup >r >r
  loading @ >r true loading !
  ['] evaluate catch
  r> loading !  r> r>                         \ code text length
  2 pick 0= loading @ 0= and if 2dup add-to-program then
  free-file throw ;

false value all-saved                    \ before loading
: load ( "name" -- )
  parse-name check-name
  this-task first-task <> if load-file exit then   \ not a part of the program
  2dup current!
  program-changed? 0= to all-saved
  ['] load-file catch ?dup if 0 current-file c! throw then
  all-saved if program-text nip to saved-length then ;

\ Runs the file called "startup", if there is one, when the system starts.
: run-startup ( -- )
  disk-size 0= if exit then
  s" startup" file-exists? 0= if exit then
  true loading ! s" startup" ['] load-file catch false loading !
  if 2drop ." The file startup did not finish." cr then ;

public write-file file-exists? read-file free-file delete-file files view
public program new save delete load run-startup
