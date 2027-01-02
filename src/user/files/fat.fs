\ Reading disks in the FAT format, which other computers use for USB sticks, for example.
\ FAT-WRITE.FS changes them. Both are only used by the server for files (server.fs).
\
\ A disk has a volume at its start, or several that its partition table lists. A
\ volume consists of a sector that describes it, the file allocation table, and the data
\ in clusters of one or more sectors. A file is a chain of clusters anywhere on the
\ volume: for each one, the table has the number of the next. The entries of the table
\ have 12, 16 or 32 bits, depending on how many clusters there are.

\ The volumes. Each has these cells, and then its name.

0 value volume-count
false value volumes-known
0 value volume                           \ the one that the words below work on

: volume-cell: ( offset "name" -- offset ) dup ['] volume >body part-of: cell+ ;
structure                                \ in the current volume
  volume-cell: volume-drive              \ number of the disk
  volume-cell: volume-sectors
  volume-cell: fat-start                 \ these three are sectors of the disk
  volume-cell: root-start
  volume-cell: data-start
  volume-cell: root-bytes                \ 0 if the outermost folder is a chain, too
  volume-cell: root-cluster              \ where that starts
  volume-cell: cluster-bytes
  volume-cell: cluster-limit             \ above the last number of a cluster
  volume-cell: fat-bits
  volume-cell: fat-length                \ sectors of one copy of the table
  volume-cell: fat-copies                \ 0 if this driver cannot change them
  volume-cell: last-taken                \ the cluster that was taken last
  volume-cell: info-sector               \ has the number of free clusters, or 0
  volume-cell: serial-mark               \ see VOLUME-MARK
  volume-cell: volume-name               \ up to 11 characters
8 + end-structure volume-size
8 volume-size table: nth-volume

: volume! ( n -- ) nth-volume to volume ;
: cluster-sectors ( -- n ) cluster-bytes @ sector-bytes / ;

\ The first sector of a volume

sector-bytes buffer: first-sector
: first: ( offset n "name" -- offset ) over first-sector + constant + ;    \ the address of a part
structure
  11 +                                   \ a jump, and who has formatted it
  2 first: first-sector-size
  1 first: first-cluster-size            \ in sectors
  2 first: first-fat-place
  1 first: first-fat-copies
  2 first: first-root-entries
  2 first: first-sectors                 \ 0 if the number does not fit
  1 +
  2 first: first-fat-length              \ the same
  8 +
  4 first: first-sectors-long
\ FAT32 has more from here on, and the others have the label here.
  dup 2 + 1 first: first-label-mark drop
  dup 7 + 11 first: first-label drop
  4 first: first-fat-length-long
  2 first: first-fat-flags
  2 +
  4 first: first-root-cluster
  2 first: first-info-sector
  16 +
  1 first: first-long-label-mark
  4 +
  11 first: first-long-label
drop
first-sector 510 + constant first-end-mark
: fat-sectors   ( -- n ) first-fat-length w@ ?dup 0= if first-fat-length-long l@ then ;
: total-sectors ( -- n ) first-sectors w@ ?dup 0= if first-sectors-long l@ then ;

: describes-fat? ( -- flag )
  first-end-mark w@ $aa55 =  first-sector-size w@ sector-bytes = and
  first-cluster-size c@ dup 0<> swap dup 1- and 0= and and       \ 1, 2, 4...
  first-fat-place w@ 0<> and  first-fat-copies c@ 1 3 within and  fat-sectors 0<> and ;

\ A label is a better name than a number, unless another volume has the same.
: label-taken? { text length | before -- flag }
  volume to before
  false volume-count 0 ?do i volume!  text length volume-name count text= or loop
  before to volume ;
: name-volume ( -- )
  0 volume-name c!
  fat-bits @ 32 = if first-long-label-mark first-long-label else first-label-mark first-label then
  { mark text | length }
  mark c@ $29 <> if exit then
  text 11 -trailing to length drop
  text length s" NO NAME" text=  text length label-taken? or  length 2 < or if exit then
  text length volume-name place-text ;

: add-volume { drive sector | clusters info -- } \ described by FIRST-SECTOR
  volume-count ['] nth-volume need-entry to volume
  sector first-fat-place w@ + fat-start !
  fat-start @ fat-sectors first-fat-copies c@ * + root-start !
  first-root-entries w@ 32 * root-bytes !
  root-start @ root-bytes @ sectors + data-start !
  total-sectors volume-sectors !
  first-cluster-size c@ sector-bytes * cluster-bytes !
  sector total-sectors + data-start @ - first-cluster-size c@ / to clusters
  clusters 4085 < if 12 else clusters 65525 < if 16 else 32 then then fat-bits !
  \ There cannot be more clusters than the table has entries.
  clusters 2 +  fat-sectors 4096 * fat-bits @ /  min cluster-limit !
  drive volume-drive !  first-root-cluster l@ root-cluster !
  fat-sectors fat-length !  first-fat-copies c@ fat-copies !  1 last-taken !  0 info-sector !
  fat-bits @ 32 = if
    first-fat-flags w@ $80 and if 0 fat-copies ! then      \ the copies differ
    first-info-sector w@ to info
    info 1 first-fat-place w@ within if sector info + info-sector ! then
  then
  cluster-limit @ 3 < if exit then
  name-volume  first-sector volume-mark serial-mark !  1 +to volume-count ;

: try-volume { drive sector -- flag }
  first-sector sector-bytes sector drive drive-read
  describes-fat? dup if drive sector add-volume then ;

: try-partition ( entry drive -- ) swap part-first @ try-volume drop ;
\ The older partition table is at the end of the first sector of a disk. Newer computers have a GPT
\ (user/drivers/partitions.fs).
create partitions 4 cells allot
: find-volumes-on { drive | entry -- }
  drive 0 try-volume if exit then
  first-end-mark w@ $aa55 <> if exit then
  first-sector gpt? if drive ['] try-partition each-partition exit then
  4 0 do
    first-sector 446 + i 16 * + to entry
    entry 4 + c@ if entry 8 + l@ else 0 then  partitions i cells + !
  loop
  4 0 do partitions i cells + @ ?dup if drive swap try-volume drop then loop ;

\ A volume keeps its number until the next start of the system, also when another disk is removed. So each disk has room for as many as it
\ has had. Those that are not there have no sectors, but still their name, so that no other volume gets that.
: keep-numbers { disk first | count -- } \ of a disk whose volumes begin with this number
  volume-count first - to count
  begin count disk drive drive-volumes @ < while
    volume-count ['] nth-volume need-entry to volume
    volume-drive @ disk <> if volume volume-size erase  disk volume-drive ! then
    0 volume-sectors !  0 fat-copies !  1 +to volume-count  1 +to count
  repeat ;
: note-count { disk count -- } count disk drive drive-volumes !  count disk note-volumes ;
: find-on-drive { disk | first -- }
  volume-count to first
  disk here? if disk ['] find-volumes-on catch dup changed-code = if throw then  if drop then then
  volume-count first - dup disk drive drive-volumes @ > if disk swap note-count else drop then
  disk first keep-numbers ;
\ This happens when a FAT disk is first needed, and after a change. A disk that does not work must not hide the others.
\ If somebody else has written to a disk in the meantime, the whole request begins again (server.fs).
: find-volumes ( -- )
  volumes-known if exit then  0 to volume-count
  drives 0 ?do i find-on-drive loop  true to volumes-known ;

\ The file allocation table. A part of it stays in memory, where FAT-WRITE.FS changes it.
\ SAVE-WINDOW writes that to all copies of the table.

4096 constant window-size
create fat-window window-size allot
-1 value window-sector  -1 value window-drive
0 value window-bytes                     \ less at the end of the table
false value window-changed

\ If an error or Ctrl-C has stopped the last change, the rest of it must not go to the
\ disk later. Every use of a disk begins with this.
: drop-changes ( -- )
  window-changed if -1 to window-sector  false to window-changed then ;
: save-window ( -- )
  window-changed 0= if exit then
  fat-copies @ 0 ?do
    fat-window window-bytes  window-sector fat-length @ i * +  volume-drive @ drive-write
  loop  false to window-changed ;

: fat-place ( offset -- address ) \ in memory, where it stays until the next one
  window-size /mod  window-size sector-bytes / * fat-start @ + { place sector }
  sector window-sector =  volume-drive @ window-drive = and 0= if
    save-window  -1 to window-sector     \ in case this fails
    fat-start @ fat-length @ + sector - sector-bytes * window-size min to window-bytes
    fat-window window-bytes sector volume-drive @ drive-read
    sector to window-sector  volume-drive @ to window-drive
  then fat-window place + ;
: fat-byte ( offset -- n ) fat-place c@ ;
: fat-number { offset bytes -- n }
  0 bytes 0 ?do offset i + fat-byte i 8 * lshift or loop ;

: cluster? ( n -- flag ) 2 cluster-limit @ within ;
: next-cluster { cluster -- cluster } \ or something else at the end
  fat-bits @ case
    12 of cluster dup 2/ + 2 fat-number  cluster 1 and if 4 rshift else $fff and then endof
    16 of cluster 2* 2 fat-number endof
    cluster 4 * 4 fat-number $fffffff and swap
  endcase ;
: cluster-sector ( cluster -- sector )
  2 - cluster-sectors * data-start @ + ;

\ Clusters that follow each other on the disk are read together.

\ XT is DRIVE-READ or DRIVE-WRITE.
: move-chain { address bytes cluster xt | end size -- }
  begin bytes 0> while
    cluster cluster? 0= abort" the file is damaged"
    cluster to end  0 to size            \ the clusters from CLUSTER to END, and their bytes
    begin
      cluster-bytes @ +to size
      end next-cluster dup end 1+ =  over cluster? and  size bytes < and
    while to end repeat                  \ the next one, elsewhere
    size bytes min to size
    address size cluster cluster-sector volume-drive @ xt execute
    size +to address  size negate +to bytes  to cluster
  repeat ;
: read-chain ( address bytes cluster -- ) ['] drive-read move-chain ;

\ Folders. One at a time is in memory, until the next one is needed.

2097152 constant max-folder-bytes        \ the limit of the format
0 value folder-text  0 value folder-bytes
0 value folder-cluster                   \ where it starts, or 0 if it is not a chain
: drop-folder ( -- )
  folder-text if folder-text folder-bytes free-file then  0 to folder-text ;
: get-folder-memory ( bytes -- )
  drop-folder  dup to folder-bytes
  file-memory to folder-text ;

\ The length of a folder is not written anywhere. A damaged chain can be a circle.
: chain-size { cluster | bytes -- bytes }
  begin cluster cluster? while
    cluster next-cluster to cluster  cluster-bytes @ +to bytes
    bytes max-folder-bytes > abort" the folder is damaged"
  repeat bytes ;
: load-folder ( cluster -- ) \ 0 is the outermost one
  ?dup 0= if
    root-bytes @ if
      0 to folder-cluster
      root-bytes @ get-folder-memory
      folder-text folder-bytes root-start @ volume-drive @ drive-read exit
    then root-cluster @
  then
  dup to folder-cluster  dup chain-size get-folder-memory
  folder-text folder-bytes rot read-chain ;

\ Entries of a folder have 32 bytes. Each file has a short name of 8 and 3 characters. If
\ that is not its real name, entries with pieces of the long name come before, the last
\ piece first. They have a checksum of the short name, because old systems may have
\ changed that without knowing about the long one.

0 value item                             \ the entry of the current file or folder
: item: ( offset n "name" -- offset ) over ['] item >body part-of: + ;
structure                                \ in the current entry
  11 +                                   \ the short name
  1 item: item-kind                      \ bits, such as 16 for a folder
  1 item: item-case                      \ whether parts of the short name are in small letters
  1 item: item-sum                       \ in a piece of a long name: the checksum
  4 +
  2 item: item-used-date
  2 item: item-cluster-high              \ the upper half
  2 item: item-time
  2 item: item-date
  2 item: item-cluster-low
  4 item: item-bytes
drop
create item-name 256 allot
create item-short 13 allot
0 value next-piece                       \ the piece that has to come next, or -1
0 value first-piece                      \ address of the entry with the first one
0 value item-start                       \ address of the first entry of the current file

: item-folder? ( -- flag ) item-kind c@ $10 and 0<> ;

: item-cluster ( -- n )
  item-cluster-low w@  fat-bits @ 32 = if item-cluster-high w@ 16 lshift or then ;

create piece-places                      \ of the characters in an entry
  1 c, 3 c, 5 c, 7 c, 9 c, 14 c, 16 c, 18 c, 20 c, 22 c, 24 c, 28 c, 30 c,
: visible ( char -- char ) dup printable? 0= if drop [char] ? then ; \ the font has only ASCII
0 value piece-sum
: add-piece ( -- )
  item c@ $1f and { n | place }
  item c@ $40 and if
    n to next-piece  item-sum c@ to piece-sum
    n 13 * 255 min item-name c!  item to first-piece
  then
  n next-piece <>  n 0= or  item-sum c@ piece-sum <> or if -1 to next-piece exit then
  n 1- to next-piece
  next-piece 13 * to place               \ in the name
  13 0 do
    place i + 255 < if
      piece-places i + c@ item + w@      \ character
      dup 0= if place i + item-name c@ min item-name c! then
      visible  place i + 1+ item-name + c!
    then
  loop ;
: short-sum ( -- n )
  0 11 0 do dup 1 and 7 lshift swap 1 rshift or item i + c@ + $ff and loop ;

: add-part { text length lower? -- } \ without the blanks at the end
  text length -trailing bounds ?do
    i c@ visible
    lower? if dup [char] A [char] Z 1+ within if 32 + then then
    item-short append-char
  loop ;
: make-names ( -- )
  0 item-short c!
  item 8 item-case c@ 8 and add-part
  item 8 + c@ bl <> if [char] . item-short append-char  item 8 + 3 item-case c@ 16 and add-part then
  next-piece 0= short-sum piece-sum = and if first-piece to item-start else
    item-short count item-name place-text  item to item-start
  then ;

\ Goes to the next file or folder after an offset, first 0.
: next-item { offset -- offset true | false }
  -1 to next-piece
  begin
    offset folder-bytes < if offset folder-text + to item item c@ else 0 then
    0= if false exit then
    32 +to offset
    item c@ $e5 = item c@ [char] . = or if -1 to next-piece else   \ deleted, . or ..
      item-kind c@ $3f and $0f = if add-piece else
        item-kind c@ 8 and if -1 to next-piece else make-names offset true exit then
      then
    then
  again ;

: find-item { name length -- flag }
  0 begin next-item while
    name length item-name count text=  name length item-short count text= or
    if drop true exit then
  repeat false ;

\ Paths: "docs/letters/first.txt"

: open-folder ( path length -- flag ) \ loads it, if there is one
  0 load-folder
  begin dup while
    [char] / split dup if
      find-item if item-folder? else false then 0= if 2drop false exit then
      item-cluster load-folder
    else 2drop then
  repeat 2drop true ;
: last-part { path length -- offset } \ of what comes after the last slash
  begin length while
    path length last-char [char] / = if length exit then  -1 +to length
  repeat 0 ;
: find-file { path length | name -- flag }
  path length last-part to name
  path name open-folder 0= if false exit then
  path length name /string find-item if item-folder? 0= else false then ;

: fat-exists? ( path length -- flag ) find-file ;
: fat-read ( path length -- text length )
  find-file 0= abort" there is no file of that name"
  item-bytes l@ dup file-memory { bytes text }
  text bytes item-cluster ['] read-chain catch ?dup if
    text bytes free-file throw then
  text bytes ;

\ The name of a volume stands before a colon: "1:", or its label, as in "shared:docs".
: digits>n { text length | n -- n } \ 0 if there is anything else
  0 to n
  length 1 10 within 0= if 0 exit then
  text length bounds do
    i c@ [char] 0 - dup 10 u< 0= if drop 0 exit then  n 10 * + to n
  loop n ;

: volume-named ( text length -- flag ) \ and makes it the current one
  { text length | n -- }
  text length digits>n to n
  n 1 volume-count 1+ within if n 1- volume! true exit then
  volume-count 0 ?do i volume!  text length volume-name count text= if true exit then loop
  n 0> abort" there is no disk of that number"  false ;
\ A name without a colon is on the disk with the shared folder.
: on-shared? ( -- flag ) volume-drive @ shared-drive = ;    \ the current volume
: shared-volume? ( -- flag ) \ whether there is one, and makes it the current one
  find-volumes  volume-count 0 ?do i volume!  on-shared? if true unloop exit then loop  false ;
: fat-path { name length -- path length } \ makes its disk the current one
  find-volumes drop-changes
  name length [char] : first-of length = if
    shared-volume? 0= abort" there is no shared folder; begin the name with a disk, as in 1:"
    name length exit
  then
  name length [char] : split volume-named 0= abort" there is no disk of that name"
  volume-sectors @ 0= abort" that disk was removed" ;
