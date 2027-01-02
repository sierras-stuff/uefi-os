\ The server for files. DRIVE-READ and DRIVE-WRITE are services here that can reach the disks. The kernel
\ refuses to write to those that nobody has allowed. FAT disks are the work of fat.fs, and the data
\ disk is that of data.fs. The kernel only knows the disks, and asks for what is on them.
\
\ It works on one request at a time, so nobody can see a change that is only half done. If it ends in the
\ middle of one, that is the same for the disk as if the power had failed (fat-write.fs, data.fs).

\ ---- What it remembers of FAT disks: a part of the file allocation table, a folder, and a place in a file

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

\ ---- Requests. Each word returns a text and a number. The names of those for the data disk begin with
\ "data-".

mail-size buffer: reply
: item-stamp ( -- n ) item 32 checksum ;
: for-find ( -- text length size ) \ or -1. The text is the number that FILE-STAMP returns.
  0 data-after find-named 0= if -1 no-text exit then
  item-stamp reply !  reply 8  item-bytes l@ ;
: data-for-find ( -- text length size )
  0 data-after without-disk data-find dup 0= if drop -1 no-text exit then
  dup record-stamp @ reply !  reply 8  rot record-size @ ;

\ Numbers: stamp, offset, bytes, and the address where they go. The answer is 1 if the file has changed.
: wanted-part { size -- address bytes offset } \ of a file with that size
  1 number size u>  2 number size 1 number - u> or  abort" that is not a part of the file"
  3 number 2 number shared-by-sender? 0= abort" that memory is not shared"
  3 number 2 number 1 number ;
: for-read ( -- text length n )
  4 data-after find-named if item-stamp 0 number = else false then
  0= if 1 no-text exit then
  item-bytes l@ wanted-part cluster-at read-chain  0 no-text ;
: data-for-read ( -- text length n )
  4 data-after without-disk data-find { record }
  record if record record-stamp @ 0 number = else false then
  0= if 1 no-text exit then
  record record-size @ wanted-part
  dup block-bytes mod abort" a part of a file has to begin with a block"
  record ['] drive-read move-contents  0 no-text ;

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
: list-matches ( -- text length next )
  0 number max-files min 0 max reply { at place | record }
  begin at next-place while
    record-of to record to at
    record pairs-of pair-value nip listed-name 1+ place +  reply mail-size + >
    if reply place over - at exit then
    record record-size @ place listed-size !  false place listed-folder? !
    record pairs-of pair-value place listed-name place-text
    place listed-name count + to place  at 1+ to at
  repeat drop reply place over - 0 ;
: data-for-list ( -- text length next )
  open-data  1 data-after without-disk nip abort" the data disk has no folders"
  s" " prepare-query list-matches ;
: for-query ( -- text length next ) open-data  1 data-after prepare-query list-matches ;

\ Changes begin with nothing in memory. So after an error, there is no folder with entries that are not
\ on the disk.
: path-to-change ( n -- path length ) \ what follows after N numbers, on its volume
  forget-disks  data-after fat-path  volume-drive @ fat-copies @ 0<> check-changeable ;
: check-expected ( now -- ) \ the stamp of what is there; see WRITE-OVER
  0 number { now expected }
  expected any-file =  now expected = or if exit then
  expected -1 = abort" that file exists already"  true abort" that file was changed elsewhere" ;
\ Numbers: what is expected, time, date, bytes, address
: new-contents ( -- address bytes )
  3 number if
    4 number 3 number shared-by-sender? 0= abort" that memory is not shared"
  then 4 number 3 number ;
: for-write ( -- text length n )
  5 path-to-change { path length }
  path length find-file if item-stamp else -1 then check-expected
  1 number to write-time  2 number to write-date
  new-contents path length fat-write  0 no-text ;
: for-delete ( -- text length n ) 0 path-to-change fat-delete  0 no-text ;

\ The date and time of a FAT disk, as numbers that people can read: 20261229 and 235958
: readable-date ( n -- n )
  dup 9 rshift 1980 + 10000 *  over 5 rshift 15 and 100 * +  swap 31 and + ;
: readable-time ( n -- n )
  dup 11 rshift 10000 *  over 5 rshift 63 and 100 * +  swap 31 and 2* + ;
: data-for-write ( -- text length n )
  5 data-after without-disk { name length }
  name length data-find ?dup if record-stamp @ else -1 then check-expected
  new-contents name length  1 number readable-time  2 number readable-date  data-write  0 no-text ;
: data-for-delete ( -- text length n ) 0 data-after without-disk data-delete  0 no-text ;
\ As requests are done in their order, this only waits for those before it.
: for-wait ( -- text length n ) 0 no-text ;

\ The answer consists of names and values, with the length in front of each.
0 value reply-end
: put-attribute ( name length value length -- )
  2swap reply-end place-text  reply-end count + to reply-end
  reply-end place-text  reply-end count + to reply-end ;
: put-known { name length size date time -- }
  reply to reply-end
  s" name" name length put-attribute    s" size" size n>text put-attribute
  s" date" date n>text put-attribute  s" time" time n>text put-attribute ;
: whole-reply ( -- text length n ) reply reply-end over - 0 ;
: for-attributes ( -- text length n )
  0 data-after find-named 0= abort" there is no file of that name"
  item-name count item-bytes l@  item-date w@ readable-date  item-time w@ readable-time  put-known
  whole-reply ;
: data-for-attributes ( -- text length n )
  0 data-after without-disk data-find dup 0= abort" there is no file of that name"
  { record | pair }
  record pairs-of to pair
  pair pair-value  record size-of  record date-of  record time-of  put-known
  record record-pairs w@ 1 ?do
    pair next-pair to pair  pair pair-name pair pair-value put-attribute
  loop whole-reply ;
\ The number is the length of the name. The settings come after it.
: for-set ( -- text length n )
  1 data-after 0 number { text length size }
  size 0 length 1+ within 0= abort" that request is too short"
  text size data-name? 0= abort" only files on the data disk can have attributes of their own"
  text size without-disk  text length size /string  data-set  0 no-text ;

\ A list can be too long for one answer. The number in the request says where to go on, first 0, and that in the
\ answer where the next part begins, or 0 at the end.
: reply-list { count size put | first part -- text length next } \ put: n address --
  0 number 0 max count min to first
  mail-size size /  count first - min to part
  part 0 ?do first i +  i size * reply +  put execute loop
  reply part size *  first part + dup count = if drop 0 then ;

\ Volumes, as they are for others
\ If the firmware could not read the first sector of its disk, every volume with the kernel and the files of Forth counts, and others take the
\ first of them.
: has-system? ( -- flag ) s" efi/boot/bootx64.efi" find-file if s" forth/load.fs" find-file else false then ;
: started-from? ( -- flag ) \ the current volume
  volume-sectors @ 0= if false exit then
  system-mark if serial-mark @ system-mark = exit then
  0 to known-volume  ['] has-system? catch dup changed-code = if throw then  if false then ;
: put-volume { place -- } \ the current one
  place listed-volume-size erase
  volume-drive @ place listed-drive !  volume-sectors @ place listed-sectors !
  fat-copies @ 0<> place listed-changeable? !  on-shared? place listed-shared? !
  started-from? place listed-system? !
  volume-name count place listed-label place-text ;
: reply-volume ( n address -- ) swap volume! put-volume ;
: for-volumes ( -- text length next ) find-volumes  volume-count listed-volume-size ['] reply-volume reply-list ;
: for-volume ( -- text length n ) 0 data-after fat-path 2drop  reply put-volume  reply listed-volume-size 0 ;

\ Creating a data disk (new-data.fs)
: reply-place ( n address -- ) swap nth-place swap place-size move ;
: for-places ( -- text length next ) 0 number 0= if find-new-places then  place-count place-size ['] reply-place reply-list ;
: for-format ( -- text length n ) make-empty  false to data-ready  0 no-text ;

\ In the order of common/files/requests.fs: how many numbers come before the name, the word for FAT
\ disks, and that for the data disk
create file-words-for
  0 , ' for-find ,   ' data-for-find ,
  4 , ' for-read ,   ' data-for-read ,
  1 , ' for-list ,   ' data-for-list ,
  5 , ' for-write ,  ' data-for-write ,
  0 , ' for-delete , ' data-for-delete ,
  0 , ' for-wait ,   ' for-wait ,
  0 , ' for-attributes , ' data-for-attributes ,
  1 , ' for-set ,    ' for-set ,
  1 , ' for-query ,  ' for-query ,
  1 , ' for-volumes , ' for-volumes ,
  0 , ' for-volume , ' for-volume ,
  1 , ' for-places , ' for-places ,
  0 , ' for-format , ' for-format ,
: do-file-request ( code -- text length n )
  dup 0 file-requests within 0= abort" the server for files knows no such request"
  3 cells * file-words-for +
  dup @ data-after data-name? if cell+ then  cell+ @ execute ;

\ The list of disks is a copy of that in the kernel.
: take-drives ( -- )
  drive-list to shared-drive to data-drive to drives { list }
  drives 0 ?do i drive-bytes * list +  i ['] drive need-entry  drive-bytes move loop
  list drives drive-bytes * text-pages free-pages ;
\ If a disk is changed in the middle of a request, that begins again.
: file-reply { text length code -- text length n }
  text length begin-request
  begin
    disks-changed? if take-drives  forget-disks  false to data-ready  false to volumes-known then
    code ['] do-file-request catch dup 0= if drop exit then
    dup changed-code <> if throw then  2drop
  again ;
: serve-files { xt -- } \ with the word for messages
  decimal                                \ for the numbers in texts
  begin-disks  forget-disks
  xt serve-messages ;
: run-file-server ( -- ) ['] file-reply serve-files ;

server: file-server run-file-server
  uses-disks
