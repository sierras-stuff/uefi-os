\ The commands for files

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
  loop
  data-drive 0< 0= if
    data-drive drive-size 2/ 8 .r ."  KiB  data:"
    data-drive drive-writable? if ."  (can be changed)" then cr
  then ;

\ Without a second name, or if that is only a folder, the copy has the same as the file.
: copy ( "from" "to" -- )
  file-name file-name 2dup folder-name? if in-folder then copy-file ;

export files folder disks view copy
