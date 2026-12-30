\ Files on all disks. A name like "1:docs/first.txt" or "shared:first.txt" is on a FAT
\ disk, and any other name is on the data disk.
\
\ These words are for everyone. They begin with ALONE, as other tasks use the same
\ variables.

255 constant max-path                    \ the longest name of a file on any disk

: check-name ( name length -- name length )
  2dup fat-path nip nip if
    dup max-path > abort" that name is too long"
  else check-our-name then ;
: check-writable ( name length -- name length )
  2dup fat-path nip nip if
    volume-drive @ drive-writable? 0= abort" that disk can only be read; see allow-writing"
    fat-copies @ 0= abort" this kind of FAT disk can only be read"
  then ;

\ Returns the contents in memory that FREE-FILE gives back.
: read-file    ( name length -- text length )
  alone fat-path if fat-read else our-read then ;
: file-exists? ( name length -- flag )
  alone fat-path if fat-exists? else our-exists? then ;
\ On a FAT disk, any change of a file also changes its entry in the folder.
: fat-stamp   ( path length -- n )
  find-file if item 32 checksum else -1 then ;
\ Changes when the contents of the file do. -1 if there is no such file.
: file-stamp   ( name length -- n )
  alone fat-path if fat-stamp else our-stamp then ;
: write-file   ( text length name length -- )
  alone check-writable fat-path if fat-write else our-write then ;
: delete-file  ( name length -- )
  alone check-writable fat-path if fat-delete else our-delete then ;

0 value copy-text  0 value copy-bytes
: copy-file ( from length to length -- )
  alone check-writable
  2dup file-exists? abort" that file exists already"
  2swap read-file to copy-bytes to copy-text
  copy-text copy-bytes 2swap ['] write-file catch
  dup if nip nip nip nip then
  copy-text copy-bytes free-file throw ;

\ Runs a word for everything in a folder. "1:" is the outermost folder of a FAT disk, and
\ an empty name stands for the data disk, which has no folders. The word must not use files.
0 value each-word
: each-file ( folder length xt -- ) \ xt: name length size folder? --
  alone to each-word  fat-path if
    open-folder 0= abort" there is no folder of that name"
    0 begin next-item while
      item-name count item-bytes l@ item-folder? each-word execute
    repeat
  else
    nip abort" there is no folder of that name"
    read-directory
    max-files 0 do
      i entry c@ if
        i entry entry-name i entry entry-bytes l@ false each-word execute
      then
    loop
  then ;

\ Reads the name of a file from the source. One with blanks has to be in quotes.
: file-name ( "name" -- text length )
  parse-name dup if over c@ [char] " = if
    drop source drop - 1+ >in !  [char] " parse
  then then ;
: name-start ( path length -- offset ) \ of the name without its folder
  begin dup while
    1- 2dup + c@ dup [char] / = swap [char] : = or if nip 1+ exit then
  repeat nip ;
: without-folder ( path length -- name length )
  2dup name-start /string ;

\ Commands

: .file ( name length size folder? -- )
  if drop 8 spaces space type [char] / emit else 8 .r space type then cr ;
: files  ( -- ) cr s" " ['] .file each-file ;
: folder ( "name" -- ) file-name cr ['] .file each-file ;
: view   ( "name" -- ) file-name read-file cr 2dup type free-file ;

: disks ( -- )
  alone find-volumes cr
  disk-size if disk-size 2/ 8 .r ."  KiB  data disk" cr then
  volume-count 0 ?do
    i volume!  volume-sectors @ 2/ 8 .r ."  KiB  " i 1+ 0 .r ." :"
    volume-name c@ if ."  or " volume-name count type ." :" then
    volume-drive @ drive-writable? if ."  (can be changed)" then cr
  loop ;

\ Allows changes to a disk until the system restarts. The user has to ask for this, because an
\ unknown disk can belong to another system.
: allow-writing ( "name" -- )
  alone file-name fat-path 0= abort" there is no disk of that name"
  2drop volume-drive @ allow-drive ;

\ Without a second name, or if that is only a folder, the copy has the same as the file.
create new-path max-path 1+ allot
: in-folder ( path length folder length -- path length path length )
  dup max-path > abort" that name is too long"  new-path place-text
  2dup without-folder  dup new-path c@ + max-path > abort" that name is too long"
  new-path append-text  new-path count ;
: folder-name? ( text length -- flag ) \ ends like a folder, or is empty
  dup 0= if 2drop true exit then  last-char dup [char] : = swap [char] / = or ;
: copy ( "from" "to" -- )
  file-name file-name 2dup folder-name? if in-folder then copy-file ;

\ The same for processes. They can use all files, like any word.

: check-name-for ( name length -- name length ) 2dup borrow check-name 2drop ;
2 2 ' check-name-for service-by check-name
: check-writable-for ( name length -- name length ) 2dup borrow check-writable 2drop ;
2 2 ' check-writable-for service-by check-writable
: file-stamp-for ( name length -- n ) borrow file-stamp ;
2 1 ' file-stamp-for service-by file-stamp
: file-exists-for ( name length -- flag ) borrow file-exists? ;
2 1 ' file-exists-for service-by file-exists?
: read-file-for ( name length -- text length )
  borrow read-file  2dup ['] lend catch  dup >r if 2drop 0 0 then
  2swap free-file  r> throw ;
2 2 ' read-file-for service-by read-file
: write-file-for ( text length name length -- ) borrow 2swap borrow 2swap write-file ;
4 0 ' write-file-for service-by write-file
