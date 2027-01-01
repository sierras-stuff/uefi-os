\ The commands for files: FILES, FOLDER, VIEW, COPY, DISKS, ATTRIBUTES, SET and FIND

default-words system-words internals file-words internals driver-words internals
part file-commands

: .file ( name length size folder? -- )
  if drop 8 spaces space type [char] / emit else 8 .r space type then cr ;
: show-files  ( -- ) cr s" " ['] .file each-file ;
: show-folder ( name length -- ) cr ['] .file each-file ;
: show-file   ( name length -- ) read-file cr 2dup type free-file ;

: .volume { volume n -- }
  volume listed-sectors @ 2/ 8 .r ."  KiB  " n 1+ 0 .r ." :"
  volume listed-label c@ if ."  or " volume listed-label count type ." :" then
  volume listed-drive @ drive-writable? if ."  (can be changed)" then cr ;
: show-disks ( -- )
  cr
  data-drive 0< 0= if
    data-drive drive-size 2/ 8 .r ."  KiB  data:"
    data-drive drive-writable? if ."  (can be changed)" then cr
  then
  ['] .volume each-volume ;

\ Without a second name, or if that is only a folder, the copy has the same as the file.
: make-copy ( from length to length -- )
  2dup folder-name? if in-folder then copy-file ;

\ Files on the data disk, by what is known about them
: .attribute ( attribute length value length -- )
  2swap dup >r type  12 r> - 1 max spaces  type cr ;
: show-attributes ( name length -- ) cr ['] .attribute each-attribute ;
: change-attributes ( name length settings length -- ) 2swap set-attributes ;
: show-found ( query length -- ) cr ['] .file each-found ;

export show-files show-folder show-file make-copy show-disks show-attributes change-attributes show-found
