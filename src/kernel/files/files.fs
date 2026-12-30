\ Files on all disks. A name like "1:docs/first.txt" says on which one the file is. Without a disk,
\ as in "docs/first.txt", it is in the shared folder.
\
\ These words are for everyone. They begin with ALONE, as other tasks use the same
\ variables.

255 constant max-path                    \ the longest name of a file on any disk

\ Without the disk if that is the shared one, so that a file has the same name everywhere.
: plain-name ( name length -- name length )
  alone { name length }
  name length [char] : scan nip 0= if name length exit then
  name length fat-path  on-shared? 0= if 2drop name length then ;
: check-name ( name length -- name length )
  plain-name  dup 0= abort" a file needs a name"
  dup max-path > abort" that name is too long" ;
: can-change? ( name length -- flag ) \ whether its disk allows that
  alone fat-path 2drop  volume-drive @ drive-writable? ;
: check-writable ( name length -- name length )
  alone 2dup can-change? 0= abort" that disk can only be read; see allow-writing"
  fat-copies @ 0= abort" this kind of FAT disk can only be read" ;

\ Returns the contents in memory that FREE-FILE gives back.
: read-file    ( name length -- text length ) alone fat-path fat-read ;
: file-exists? ( name length -- flag ) alone fat-path fat-exists? ;
\ Changes when the contents of the file do, as any change of a file also changes its entry in the
\ folder. -1 if there is no such file.
: file-stamp   ( name length -- n )
  alone fat-path find-file if item 32 checksum else -1 then ;
: write-file   ( text length name length -- ) alone note-time check-writable fat-path fat-write ;
: delete-file  ( name length -- ) alone check-writable fat-path fat-delete ;

0 value copy-text  0 value copy-bytes
: copy-file ( from length to length -- )
  alone check-writable
  2dup file-exists? abort" that file exists already"
  2swap read-file to copy-bytes to copy-text
  copy-text copy-bytes 2swap ['] write-file catch
  dup if nip nip nip nip then
  copy-text copy-bytes free-file throw ;

\ Runs a word for everything in a folder. "1:" is the outermost folder of a disk, and an empty name
\ is the shared folder. The word must not use files.
0 value each-word
: each-file ( folder length xt -- ) \ xt: name length size folder? --
  alone to each-word  fat-path open-folder 0= abort" there is no folder of that name"
  0 begin next-item while
    item-name count item-bytes l@ item-folder? each-word execute
  repeat ;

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
  volume-count 0 ?do
    i volume!  volume-sectors @ 2/ 8 .r ."  KiB  " i 1+ 0 .r ." :"
    volume-name c@ if ."  or " volume-name count type ." :" then
    volume-drive @ drive-writable? if ."  (can be changed)" then cr
  loop ;

\ Allows changes to a disk until the system restarts. The user has to ask for this, because an
\ unknown disk can belong to another system.
: allow-writing ( "name" -- )
  alone file-name  2dup [char] : scan nip 0= abort" there is no disk of that name"
  fat-path 2drop  volume-drive @ allow-drive ;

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

\ For words that return the same name or the end of it
: end-of-name { name length xt | rest -- name length }
  name length borrow xt execute to rest drop  name length + rest -  rest ;
: check-name-for ( name length -- name length ) ['] check-name end-of-name ;
2 2 ' check-name-for service-by check-name
: plain-name-for ( name length -- name length ) ['] plain-name end-of-name ;
2 2 ' plain-name-for service-by plain-name
: can-change-for ( name length -- flag ) borrow can-change? ;
2 1 ' can-change-for service-by can-change?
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
: copy-file-for ( from length to length -- ) borrow 2swap borrow 2swap copy-file ;
4 0 ' copy-file-for service-by copy-file
