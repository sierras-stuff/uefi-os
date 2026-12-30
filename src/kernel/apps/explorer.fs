\ What the kernel does for the file explorer, whose window has a process (user/explorer/window.fs)

: open-file ( path length -- ) open-text show-editor ;
: open-file-for ( path length -- ) borrow open-file ;
2 0 ' open-file-for service-by open-file

\ Types the command to load the file, so that it can be seen and repeated.
create fx-command max-line allot
: run-file ( path length -- )
  busy? abort" a command is still running"
  dup 8 + max-line > abort" that name is too long"
  2dup [char] " scan nip abort" a name cannot have quotes"
  s" load " fx-command place-text  [char] " fx-command append-char
  fx-command append-text  [char] " fx-command append-char
  show-forth fx-command count enter-line ;
: run-file-for ( path length -- ) borrow run-file ;
2 0 ' run-file-for service-by run-file
0 0 service show-forth

: other-disk ( -- path length ) \ the first other disk that can be changed, or an empty text
  alone find-volumes volume-count 0 ?do
    i disk-name  volume-drive @ drive-writable?  on-shared? data-drive 0< and 0= and if
      fx-command place-text  [char] : fx-command append-char  fx-command count unloop exit
    then 2drop
  loop s" " ;
: other-disk-for ( -- path length ) other-disk answer ;
0 2 ' other-disk-for service-by other-disk

\ A new process begins with a copy of these, so it shows the same folder as the last one.
create start-path max-path 1+ allot  0 start-path c!
false value start-disks?
: keep-place ( path length other length disks? -- )
  to start-disks?  max-path min fx-other place-text  max-path min start-path place-text ;
: keep-place-for ( path length other length disks? -- ) >r borrow 2swap borrow 2swap r> keep-place ;
5 0 ' keep-place-for service-by keep-place
