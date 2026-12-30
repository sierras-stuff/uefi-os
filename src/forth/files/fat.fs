\ Reading disks in the FAT format, which other computers use for USB sticks and the like.
\ FAT-WRITE.FS changes them.
\
\ A disk has a volume at its start, or several that its partition table lists. A
\ volume consists of a sector that describes it, the file allocation table, and the data
\ in clusters of one or more sectors. A file is a chain of clusters anywhere on the
\ volume: for each one, the table has the number of the next. The entries of the table
\ have 12, 16 or 32 bits, depending on how many clusters there are.
\
\ This is a part of the kernel, because most of Forth is itself on such a disk, see BOOT.FS.

\ WORDLIST is not there yet, and what it uses can only be seen from inside of the system.
' new-wordlist forth execute file-words

\ Memory for a file
: file-pages ( bytes -- n ) 4095 + 4096 / 1 max ;
: file-memory ( bytes -- address )
  file-pages pages dup 0= abort" there is not enough memory" ;
: free-file ( text length -- ) file-pages free-pages ;

\ The volumes. Each has these cells, and then its name.

9 constant max-volumes                   \ so that one digit is enough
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
  volume-cell: fat-copies                \ 0 if we do not know how to change them
  volume-cell: last-taken                \ the cluster that was taken last
  volume-cell: info-sector               \ has the number of free clusters, or 0
  volume-cell: volume-name               \ up to 11 characters
8 + end-structure volume-size
max-volumes volume-size table: nth-volume

: volume! ( n -- ) nth-volume to volume ;
: cluster-sectors ( -- n ) cluster-bytes @ sector-bytes / ;

\ The first sector of a volume

sector-bytes buffer: first-sector
: first-c ( offset -- n ) first-sector + c@ ;
: first-w ( offset -- n ) first-sector + w@ ;
: first-l ( offset -- n ) first-sector + l@ ;
: fat-sectors   ( -- n ) 22 first-w ?dup 0= if 36 first-l then ;
: total-sectors ( -- n ) 19 first-w ?dup 0= if 32 first-l then ;

: describes-fat? ( -- flag )
  510 first-w $aa55 =
  11 first-w sector-bytes = and                   \ bytes in a sector
  13 first-c dup 0<> swap dup 1- and 0= and and   \ sectors in a cluster: 1, 2, 4...
  14 first-w 0<> and                     \ sectors before the table
  16 first-c 1 3 within and              \ copies of the table
  fat-sectors 0<> and ;

\ A label is a better name than a number, unless another volume has the same.
: label-taken? ( text length -- flag )
  volume >r
  false volume-count 0 ?do i volume! 2 pick 2 pick volume-name count text= or loop
  r> to volume nip nip ;
: name-volume ( -- )
  0 volume-name c!
  fat-bits @ 32 = if 66 else 38 then first-c $29 <> if exit then
  first-sector fat-bits @ 32 = if 71 else 43 then +
  11 -trailing
  2dup s" NO NAME" text= >r 2dup label-taken? r> or over 2 < or
  if 2drop else volume-name place-text then ;

: add-volume ( drive sector -- ) \ described by FIRST-SECTOR
  volume-count max-volumes = if 2drop exit then
  volume-count volume!
  dup 14 first-w + fat-start !
  fat-start @ fat-sectors 16 first-c * + root-start !
  17 first-w 32 * root-bytes !
  root-start @ root-bytes @ sectors + data-start !
  total-sectors volume-sectors !
  total-sectors + data-start @ - 13 first-c /        \ drive clusters
  13 first-c sector-bytes * cluster-bytes !
  dup 4085 < if 12 else dup 65525 < if 16 else 32 then then fat-bits !
  \ There cannot be more clusters than the table has entries.
  2 + fat-sectors 4096 * fat-bits @ / min cluster-limit !
  volume-drive !  44 first-l root-cluster !
  fat-sectors fat-length !  16 first-c fat-copies !  1 last-taken !  0 info-sector !
  fat-bits @ 32 = if
    40 first-w $80 and if 0 fat-copies ! then      \ the copies differ
    48 first-w dup 1 14 first-w within
    if fat-start @ 14 first-w - + info-sector ! else drop then
  then
  cluster-limit @ 3 < if exit then
  name-volume  1 +to volume-count ;

: try-volume ( drive sector -- flag )
  2dup first-sector sector-bytes 2swap swap drive-read
  describes-fat? dup if >r add-volume r> else nip nip then ;

\ Newer computers use the partition table of UEFI, called GPT. Sector 1 says where it is, how
\ many entries it has, and their size. An entry has a kind, which is 0 if it is not used, and
\ at 32 the first sector.
sector-bytes buffer: gpt-sector
0 value gpt-start  0 value gpt-entry-size
: find-in-gpt ( drive -- )
  dup >r  gpt-sector sector-bytes 1 r> drive-read
  gpt-sector 8 s" EFI PART" text= 0= if drop exit then
  gpt-sector 72 + @ to gpt-start  gpt-sector 84 + l@ to gpt-entry-size
  \ An entry must not go over the end of a sector.
  gpt-entry-size dup 128 = over 256 = or swap 512 = or 0= if drop exit then
  gpt-sector 80 + l@ 128 min 0 ?do       \ drive
    i gpt-entry-size * sector-bytes /mod \ drive place sector
    gpt-start +  2 pick >r  gpt-sector sector-bytes rot r> drive-read
    gpt-sector +  dup @ if 2dup 32 + @ try-volume drop then drop
  loop drop ;

\ The older partition table is at the end of the first sector of a disk. If there is a GPT, it
\ has only one entry, of the kind $ee, to keep old systems away.
create partitions 4 cells allot
: find-volumes-on ( drive -- )
  dup 0 try-volume if drop exit then
  510 first-w $aa55 <> if drop exit then
  450 first-c $ee = if find-in-gpt exit then
  4 0 do i 16 * 446 + dup 4 + first-c if 8 + first-l else drop 0 then
    partitions i cells + ! loop
  4 0 do partitions i cells + @ ?dup if over swap try-volume drop then loop drop ;

\ Disks cannot be exchanged while the system runs, so this happens once, when somebody
\ asks. A disk that does not work must not hide the others.
: find-volumes ( -- )
  volumes-known if exit then  true to volumes-known
  drives 0 ?do i ['] find-volumes-on catch if drop then loop ;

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
  window-size /mod  window-size sector-bytes / * fat-start @ +
  dup window-sector = volume-drive @ window-drive = and if drop else
    save-window  -1 to window-sector     \ in case this fails
    fat-start @ fat-length @ + over - sector-bytes * window-size min to window-bytes
    fat-window window-bytes 2 pick volume-drive @ drive-read
    to window-sector  volume-drive @ to window-drive
  then fat-window + ;
: fat-byte ( offset -- n ) fat-place c@ ;
: fat-number ( offset bytes -- n )
  0 swap 0 ?do over i + fat-byte i 8 * lshift or loop nip ;

: cluster? ( n -- flag ) 2 cluster-limit @ within ;
: next-cluster ( cluster -- cluster ) \ or something else at the end
  fat-bits @ case
    12 of dup dup 2/ + 2 fat-number swap 1 and if 4 rshift else $fff and then endof
    16 of 2* 2 fat-number endof
    swap 4 * 4 fat-number $fffffff and swap
  endcase ;
: cluster-sector ( cluster -- sector )
  2 - cluster-sectors * data-start @ + ;

\ Clusters that follow each other on the disk are read together.
0 value chain-to  0 value chain-bytes  0 value run-start  0 value run-end
: run-bytes ( -- n ) run-end run-start - cluster-bytes @ * ;
: find-run  ( -- ) \ from RUN-START to before RUN-END
  run-start 1+ to run-end
  begin
    run-bytes chain-bytes <  run-end cluster? and
    if run-end 1- next-cluster run-end = else false then
  while 1 +to run-end repeat ;
0 value chain-word
: move-chain ( address bytes cluster xt -- ) \ xt is DRIVE-READ or DRIVE-WRITE
  to chain-word to run-start to chain-bytes to chain-to
  begin chain-bytes 0> while
    run-start cluster? 0= abort" the file is damaged"
    find-run
    run-bytes chain-bytes min            \ bytes
    chain-to over run-start cluster-sector volume-drive @ chain-word execute
    dup +to chain-to negate +to chain-bytes
    run-end 1- next-cluster to run-start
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
: chain-size ( cluster -- bytes )
  0 swap begin dup cluster? while
    next-cluster swap cluster-bytes @ +
    dup max-folder-bytes > abort" the folder is damaged" swap
  repeat drop ;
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
create item-name 256 allot
create item-short 13 allot
0 value next-piece                       \ the piece that has to come next, or -1
0 value first-piece                      \ address of the entry with the first one
0 value item-start                       \ address of the first entry of the current file

: item-kind    ( -- n ) item 11 + c@ ;
: item-folder? ( -- flag ) item-kind $10 and 0<> ;
: item-size    ( -- n ) item 28 + l@ ;
: item-cluster ( -- n )
  item 26 + w@  fat-bits @ 32 = if item 20 + w@ 16 lshift or then ;

create piece-places                      \ of the characters in an entry
  1 c, 3 c, 5 c, 7 c, 9 c, 14 c, 16 c, 18 c, 20 c, 22 c, 24 c, 28 c, 30 c,
: visible ( char -- char ) dup printable? 0= if drop [char] ? then ; \ the font has only ASCII
0 value piece-sum
: add-piece ( -- )
  item c@ $40 and if
    item c@ $1f and to next-piece  item 13 + c@ to piece-sum
    next-piece 13 * 255 min item-name c!  item to first-piece
  then
  item c@ $1f and dup next-piece <> over 0= or  item 13 + c@ piece-sum <> or
  if drop -1 to next-piece exit then
  1- dup to next-piece 13 *                    \ place in the name
  13 0 do
    dup i + 255 < if
      piece-places i + c@ item + w@      \ place character
      dup 0= if over i + item-name c@ min item-name c! then
      visible over i + 1+ item-name + c!
    then
  loop drop ;
: short-sum ( -- n )
  0 11 0 do dup 1 and 7 lshift swap 1 rshift or item i + c@ + $ff and loop ;

: add-part ( text length lower? -- ) \ without the blanks at the end
  -rot -trailing bounds ?do
    i c@ visible
    over if dup [char] A [char] Z 1+ within if 32 + then then
    item-short append-char
  loop drop ;
: make-names ( -- )
  0 item-short c!
  item 8 item 12 + c@ 8 and add-part
  item 8 + c@ bl <> if [char] . item-short append-char  item 8 + 3 item 12 + c@ 16 and add-part then
  next-piece 0= short-sum piece-sum = and if first-piece to item-start else
    item-short count item-name place-text  item to item-start
  then ;

\ Goes to the next file or folder after an offset, first 0.
: next-item ( offset -- offset true | false )
  -1 to next-piece
  begin
    dup folder-bytes < if dup folder-text + to item item c@ else 0 then
    0= if drop false exit then
    32 +
    item c@ $e5 = item c@ [char] . = or if -1 to next-piece else   \ deleted, . or ..
      item-kind $3f and $0f = if add-piece else
        item-kind 8 and if -1 to next-piece else make-names true exit then
      then
    then
  again ;

: find-item ( name length -- flag )
  0 begin next-item while
    >r 2dup item-name count text= >r 2dup item-short count text= r> or
    if r> drop 2drop true exit then r>
  repeat 2drop false ;

\ Paths: "docs/letters/first.txt"

: split-path ( path length -- rest length first length )
  2dup [char] / scan                     \ path length rest length
  rot over - >r rot >r
  dup if 1 /string then r> r> ;
: open-folder ( path length -- flag ) \ loads it, if there is one
  0 load-folder
  begin dup while
    split-path dup if
      find-item if item-folder? else false then 0= if 2drop false exit then
      item-cluster load-folder
    else 2drop then
  repeat 2drop true ;
: last-part ( path length -- offset ) \ of what comes after the last slash
  begin dup while 1- 2dup + c@ [char] / = if nip 1+ exit then repeat nip ;
: find-file ( path length -- flag )
  2dup last-part >r
  over r@ open-folder if
    r@ /string find-item if item-folder? 0= else false then
  else 2drop false then r> drop ;

: fat-exists? ( path length -- flag ) find-file ;
: fat-stamp   ( path length -- n )
  find-file if item 32 checksum else -1 then ;
: fat-read    ( path length -- text length )
  find-file 0= abort" there is no file of that name"
  item-size dup file-memory swap
  2dup item-cluster ['] read-chain catch ?dup if
    >r 2drop drop free-file r> throw
  then ;

\ The name of a volume stands before a colon: "1:", or its label, as in "shared:docs".

: volume-named ( text length -- flag ) \ and makes it the current one
  dup 1 = if
    over c@ [char] 1 - dup 0 9 within if
      dup volume-count < 0= abort" there is no disk of that number"
      volume! 2drop true exit
    then drop
  then
  volume-count 0 ?do
    i volume! 2dup volume-name count text= if 2drop true unloop exit then
  loop 2drop false ;
: fat-path ( name length -- path length true | name length false )
  2dup [char] : scan                     \ name length rest length
  dup 0= if 2drop false exit then
  find-volumes drop-changes
  3 pick 3 pick 2 pick - volume-named if
    2swap 2drop 1 /string true
  else 2drop false then ;
