\ The commands for files

: .file ( name length size folder? -- )
  if drop 8 spaces space type [char] / emit else 8 .r space type then cr ;
: files  ( -- ) cr s" " ['] .file each-file ;
: folder ( "name" -- ) file-name cr ['] .file each-file ;
: view   ( "name" -- ) file-name read-file cr 2dup type free-file ;

: .volume { volume n -- }
  volume listed-sectors @ 2/ 8 .r ."  KiB  " n 1+ 0 .r ." :"
  volume listed-label c@ if ."  or " volume listed-label count type ." :" then
  volume listed-drive @ drive-writable? if ."  (can be changed)" then cr ;
: disks ( -- )
  alone cr
  data-drive 0< 0= if
    data-drive drive-size 2/ 8 .r ."  KiB  data:"
    data-drive drive-writable? if ."  (can be changed)" then cr
  then
  ['] .volume each-volume ;

\ Without a second name, or if that is only a folder, the copy has the same as the file.
: copy ( "from" "to" -- )
  file-name file-name 2dup folder-name? if in-folder then copy-file ;

\ Files on the data disk, by what is known about them
: .attribute ( attribute length value length -- )
  2swap dup >r type  12 r> - 1 max spaces  type cr ;
: attributes ( "name" -- ) file-name cr ['] .attribute each-attribute ;
: set  ( "name" "settings" -- ) file-name 10 parse 2swap set-attributes ;
: find ( "query" -- ) 10 parse cr ['] .file each-found ;

export files folder disks view copy attributes set find
