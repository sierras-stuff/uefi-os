\ The server for files. It uses the words of common/files/fat.fs in its own process, where DRIVE-READ and
\ DRIVE-WRITE are services that can reach the disks. The kernel refuses to write to those that nobody has
\ allowed. The volumes are those that the kernel has found when the system started.
\
\ It works on one request at a time, so nobody can see a change that is only half done. If it ends in the
\ middle of one, that is the same for the disk as if the power had failed (fat-write.fs).

\ ---- What it remembers: a part of the file allocation table, a folder, and a place in a file

create known-path max-path 1+ allot      \ of the folder that is in memory
0 value known-volume                     \ and its volume, or 0 if there is none
0 value seek-volume  0 value seek-start  \ the volume of a file, and its first cluster
0 value seek-offset  0 value seek-cluster              \ a place in it, and the cluster there

: forget-disks ( -- )
  -1 to window-sector  false to window-changed  0 to known-volume  0 to seek-volume ;

: enter-folder ( path length -- flag ) \ as OPEN-FOLDER, for the current volume
  2dup known-path count text=  volume known-volume = and if 2drop true exit then
  0 to known-volume
  dup max-path > if open-folder exit then
  2dup known-path place-text  open-folder  dup if volume to known-volume then ;
: find-named ( name length -- flag ) \ as FIND-FILE, but the name can begin with a disk
  fat-path 2dup last-part { path length start }
  path start enter-folder 0= if false exit then
  path length start /string find-item if item-folder? 0= else false then ;

\ A file is read from its start to its end, so the search for a cluster goes on where the last one ended.
: cluster-at { offset -- cluster } \ of the current item
  offset cluster-bytes @ mod abort" a part of a file has to begin with a cluster"
  volume seek-volume =  item-cluster seek-start = and  offset seek-offset < 0= and 0= if
    volume to seek-volume  item-cluster dup to seek-start to seek-cluster  0 to seek-offset
  then
  begin seek-offset offset < while
    seek-cluster cluster? 0= abort" the file is damaged"
    seek-cluster next-cluster to seek-cluster  cluster-bytes @ +to seek-offset
  repeat seek-cluster ;

\ ---- Requests. Each word returns a text and a number.

mail-size buffer: reply
: item-stamp ( -- n ) item 32 checksum ;
: for-find ( -- text length size ) \ or -1. The text is the number that FILE-STAMP returns.
  0 data-after find-named 0= if -1 no-text exit then
  item-stamp reply !  reply 8  item-bytes l@ ;

\ Numbers: stamp, offset, bytes, and the address where they go. The answer is 1 if the file has changed.
: for-read ( -- text length n )
  4 data-after find-named if item-stamp 0 number = else false then
  0= if 1 no-text exit then
  1 number 2 number 3 number { offset bytes address }
  offset item-bytes l@ u>  bytes item-bytes l@ offset - u> or
  abort" that is not a part of the file"
  address bytes shared-by-sender? 0= abort" that memory is not shared"
  address bytes offset cluster-at read-chain  0 no-text ;

\ The number says where to go on, first 0. The answer has the entries that fit, and the next number, or 0
\ at the end.
: for-list ( -- text length next )
  1 data-after fat-path enter-folder 0= abort" there is no folder of that name"
  0 number reply { at place | next }
  at folder-bytes u>  at 31 and or abort" that is no place in a folder"
  begin at next-item while
    to next
    place listed-name item-name c@ 1+ +  reply mail-size + > if reply place over - at exit then
    item-bytes l@ place listed-size !  item-folder? place listed-folder? !
    item-name count place listed-name place-text
    place listed-name item-name c@ 1+ + to place  next to at
  repeat reply place over - 0 ;

\ Changes begin with nothing in memory. So after an error, there is no folder with entries that are not
\ on the disk.
: path-to-change ( n -- path length ) \ what follows after N numbers, on its volume
  forget-disks  data-after check-writable fat-path ;
: check-expected { path length expected | now -- } \ see WRITE-OVER
  expected any-file = if exit then
  path length find-file if item-stamp else -1 then to now
  now expected = if exit then
  expected -1 = abort" that file exists already"  true abort" that file was changed elsewhere" ;
\ Numbers: what is expected, time, date, bytes, address
: for-write ( -- text length n )
  5 path-to-change { path length }
  3 number if
    4 number 3 number shared-by-sender? 0= abort" that memory is not shared"
  then
  path length 0 number check-expected
  1 number to write-time  2 number to write-date
  4 number 3 number path length fat-write  0 no-text ;
: for-delete ( -- text length n ) 0 path-to-change fat-delete  0 no-text ;
\ As requests are done in their order, this only waits for those before it.
: for-wait ( -- text length n ) 0 no-text ;

create file-words-for                    \ in the order of common/files/requests.fs
' for-find , ' for-read , ' for-list , ' for-write , ' for-delete , ' for-wait ,
: do-file-request ( code -- text length n )
  dup 0 file-requests within 0= abort" the server for files knows no such request"
  cells file-words-for + @ execute ;

\ If a disk is changed in the middle of a request, that begins again.
: file-reply { text length code -- text length n }
  text length begin-request
  begin
    disks-changed? if forget-disks then
    code ['] do-file-request catch dup 0= if drop exit then
    dup changed-code <> if throw then  2drop
  again ;
: run-file-server ( -- )
  0 to folder-text  forget-disks         \ They are copies of what the kernel had.
  ['] file-reply serve-messages ;

server: file-server run-file-server
  uses-disks
