\ Files on all disks. A name like "1:docs/first.txt" or "shared:first.txt" is on a FAT
\ disk, and any other on ours. FAT disks can only be read.
\
\ These words are for everyone. They begin with ALONE, as other tasks use the same
\ variables.

255 constant max-path                    \ the longest name of a file on any disk

: check-name ( name length -- name length )
  2dup fat-path nip nip if
    dup max-path > abort" that name is too long"
  else check-our-name then ;
: check-writable ( name length -- name length )
  2dup fat-path nip nip abort" FAT disks can only be read" ;

\ Returns the contents in memory that FREE-FILE gives back.
: read-file    ( name length -- text length )
  alone fat-path if fat-read else our-read then ;
: file-exists? ( name length -- flag )
  alone fat-path if fat-exists? else our-exists? then ;
\ Changes when the contents of the file do. -1 if there is no such file.
: file-stamp   ( name length -- n )
  alone fat-path if fat-stamp else our-stamp then ;
: write-file   ( text length name length -- ) alone check-writable our-write ;
: delete-file  ( name length -- ) alone check-writable our-delete ;

0 value copy-text  0 value copy-bytes
: copy-file ( from length to length -- )
  alone check-writable
  2dup file-exists? abort" that file exists already"
  2swap read-file to copy-bytes to copy-text
  copy-text copy-bytes 2swap ['] write-file catch
  dup if nip nip nip nip then
  copy-text copy-bytes free-file throw ;

\ Runs a word for everything in a folder. "1:" is the outermost folder of a FAT disk, and
\ an empty name stands for our disk, which has no folders. The word must not use files.
0 value each-word
: each-file ( folder length xt -- ) \ xt: name length size folder? --
  alone to each-word  fat-path if
    open-folder 0= abort" there is no folder of that name"
    0 begin next-item while
      item-name count item-size item-folder? each-word execute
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
  2dup name-start tuck - >r + r> ;

\ Commands

: .file ( name length size folder? -- )
  if drop 8 spaces space type [char] / emit else 8 .r space type then cr ;
: files  ( -- ) cr s" " ['] .file each-file ;
: folder ( "name" -- ) file-name cr ['] .file each-file ;
: view   ( "name" -- ) file-name read-file cr 2dup type free-file ;

: disks ( -- )
  alone find-volumes cr
  disk-size if disk-size 2/ 8 .r ."  KiB  our own disk" cr then
  volume-count 0 ?do
    i volume!  volume-sectors @ 2/ 8 .r ."  KiB  " i 1+ 0 .r ." :"
    volume-name c@ if ."  or " volume-name count type ." :" then cr
  loop ;

\ Without a second name, the copy has the same as the file.
: copy ( "from" "to" -- )
  file-name file-name dup 0= if 2drop 2dup without-folder then copy-file ;
