\ Changing files on FAT disks.
\
\ A change touches several places on the disk, and the computer can lose power between any
\ two of them. So the order is: first what nothing refers to yet, then the one sector that
\ makes it count, and last the freeing of what is no longer needed. COMMIT between the
\ steps makes the disk keep to that. In the worst case, some clusters stay taken without belonging
\ to a file. Programs that check disks release them.

0 value disk-changes                     \ to notice that there were some

: commit ( -- ) save-window  volume-drive @ drive-flush ;

\ Changing the file allocation table

: fat-byte! ( n offset -- ) fat-place c!  true to window-changed ;
: fat-number! { n offset bytes -- }
  bytes 0 ?do n i 8 * rshift offset i + fat-byte! loop ;
$fffffff constant chain-end              \ its lower bits mean the same in all formats
: link-cluster { next cluster | place -- } \ the bits around a number stay as they are
  fat-bits @ case
    12 of
      cluster dup 2/ + to place
      cluster 1 and if next 4 lshift  place 2 fat-number $f and or
      else next $fff and  place 2 fat-number $f000 and or then
      place 2 fat-number! endof
    16 of next cluster 2* 2 fat-number! endof
    cluster 4 * to place
    next  place 4 fat-number $f0000000 and or  place 4 fat-number!
  endcase ;

\ The search for free clusters goes on where the last one ended, as on other systems.
: cluster-after ( cluster -- cluster ) 1+ dup cluster? 0= if drop 2 then ;
: need-clusters { n | cluster -- }
  last-taken @ to cluster
  cluster-limit @ 2 ?do
    n 0= if exit then
    cluster cluster-after to cluster  cluster next-cluster 0= if -1 +to n then
  loop n abort" the disk is full" ;
: take-cluster ( -- cluster )
  last-taken @ begin cluster-after dup next-cluster 0= until
  dup last-taken !  chain-end over link-cluster ;
: take-chain { n | first last -- cluster } \ 0 if n is 0
  n 0= if 0 exit then
  take-cluster dup to first to last
  n 1 ?do take-cluster dup last link-cluster to last loop  first ;
: free-chain ( cluster -- )
  begin dup cluster? while dup next-cluster 0 rot link-cluster repeat drop ;

\ FAT32 disks have a note of how many clusters are free. This driver does not update it, so the note
\ has to say that the number is unknown.
sector-bytes buffer: one-sector
: read-one  ( sector -- ) one-sector sector-bytes rot volume-drive @ drive-read ;
: write-one ( sector -- ) one-sector sector-bytes rot volume-drive @ drive-write ;
: forget-free-count ( -- )
  info-sector @ 0= if exit then
  info-sector @ read-one
  one-sector 484 + l@ $61417272 <>  one-sector 488 + l@ $ffffffff = or if exit then
  one-sector 488 + 8 $ff fill
  info-sector @ write-one ;

\ Writing entries of the folder that is in memory

: folder-sector { offset -- sector }
  folder-cluster if
    folder-cluster offset cluster-bytes @ / 0 ?do next-cluster loop cluster-sector
    offset cluster-bytes @ mod
  else root-start @ offset then sector-bytes / + ;
\ The entries of one file can lie in two sectors. The last one has the end of the folder
\ or the short name, without which the pieces of a long name mean nothing. If it goes
\ first, the file is there or not at any time, though perhaps under its short name.
: save-entries { address bytes | first offset -- }
  address folder-text - sector-bytes / sector-bytes * to first
  address bytes + 1- folder-text - sector-bytes / sector-bytes * to offset
  begin offset first >= while            \ last first
    folder-text offset + sector-bytes offset folder-sector volume-drive @ drive-write commit
    sector-bytes negate +to offset
  repeat ;

\ Room for new entries. After the last entry, there is a zero.
false value past-end
: find-gap { n | run -- address | 0 }
  false to past-end
  folder-bytes 0 ?do
    folder-text i + c@ dup 0= if true to past-end then
    $e5 = past-end or if 1 +to run else 0 to run then
    run n = if folder-text i + n 1- 32 * - exit then
  32 +loop 0 ;

\ Makes the folder longer by a cluster of zeros. On FAT12, the number that links it can lie
\ across two sectors of the table. That is the one change here that is not safe if the power
\ fails in the middle, and the format offers nothing better.
: last-cluster { cluster -- cluster } \ of its chain
  begin cluster next-cluster dup cluster? while to cluster repeat drop cluster ;
: grow-folder ( -- )
  { | new }
  folder-cluster 0= folder-bytes cluster-bytes @ + max-folder-bytes > or
  abort" the folder is full"
  1 need-clusters take-cluster to new
  one-sector sector-bytes erase
  cluster-sectors 0 ?do new cluster-sector i + write-one loop commit
  new folder-cluster last-cluster link-cluster commit
  folder-cluster load-folder ;
: make-gap ( n -- address )
  begin dup find-gap ?dup 0= while grow-folder repeat nip ;

\ Names. A new file gets a short name of 8 and 3 characters as well. If that cannot be the
\ whole name, it ends in a tilde and a number.

create new-short 11 allot
0 value short-place  0 value short-end
0 value base-length                      \ of the first part
false value short-differs                \ from the real name
: short-char ( char -- char )
  capital dup s" ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789$%'-_@~`!(){}^#&" rot scan nip 0=
  if drop [char] _  true to short-differs then ;
: put-short ( text length place end -- ) \ leaves out what does not fit
  to short-end to short-place
  bounds ?do
    i c@ dup bl = over [char] . = or  short-place short-end = or if
      drop true to short-differs
    else
      short-char new-short short-place + c!  1 +to short-place
    then
  loop ;
: last-dot { text length | n -- offset } \ or the length, if the name has no ending
  length to n
  begin n 1 > while -1 +to n  text n + c@ [char] . = if n exit then repeat length ;
\ Without N>TEXT, as what is to be written to the file may be in its memory.
: number-short { n | digits place -- }
  n begin 1 +to digits  10 / dup 0= until drop
  7 digits - base-length min to place
  [char] ~ new-short place + c!
  digits begin dup while
    n 10 mod [char] 0 + over place + new-short + c!  n 10 / to n  1-
  repeat drop ;
: short-taken? { | entry -- flag }
  folder-bytes 0 ?do
    folder-text i + to entry
    entry c@ 0= if false exit then
    entry 11 + c@ $3f and $0f <> if entry 11 new-short 11 text= if true exit then then
  32 +loop false ;
: make-short { name length | dot -- }
  new-short 11 bl fill  false to short-differs
  name length last-dot to dot
  name dot 0 8 put-short  short-place to base-length
  dot 1+ length < if name length dot 1+ /string 8 11 put-short then
  base-length 0= if true to short-differs then
  short-differs 0= if short-taken? 0= if exit then  true to short-differs then
  0 begin 1+ dup number-short short-taken? 0= until drop ;

: long-needed? ( name length -- flag )
  short-differs if 2drop true exit then
  bounds ?do i c@ lower-case? if true unloop exit then loop false ;
create not-allowed
  char " c, char * c, char : c, char < c, char > c, char ? c, char \ c, char | c,
: check-fat-name ( name length -- name length )
  dup 0= abort" a file needs a name"
  2dup last-char dup bl = swap [char] . = or
  abort" a name on a FAT disk cannot end in a dot or a blank"
  2dup bounds ?do
    i c@ dup printable? 0=  swap not-allowed 8 rot scan nip 0<> or
    abort" that name has characters that a FAT disk does not allow"
  loop ;

\ The entries of a new file: the pieces of the long name, the last one first, and then the
\ one with everything else, which ITEM points to.

0 value long-text  0 value long-length  0 value pieces
: long-char ( offset -- char ) \ a zero marks the end, and the rest is $ffff
  dup long-length < if long-text + c@ else long-length = if 0 else $ffff then then ;
: make-piece { n | entry -- } \ from 1
  item n 32 * - to entry
  entry 32 erase
  n  n pieces = if $40 or then  entry c!
  $0f entry 11 + c!  short-sum entry 13 + c!
  13 0 do  n 1- 13 * i + long-char  piece-places i + c@ entry + w!  loop ;
0 value end-bytes                        \ 1 if a zero has to follow
: make-entries { name length -- } \ in memory
  name length make-short
  name to long-text  length to long-length
  name length long-needed? if length 12 + 13 / else 0 then to pieces
  pieces 1+ make-gap to item-start  item-start pieces 32 * + to item
  \ What comes after the last entry can be anything.
  past-end  item 32 + folder-text folder-bytes + < and 1 and to end-bytes
  end-bytes if 0 item 32 + c! then
  item 32 erase  new-short item 11 move  $20 item-kind c!
  pieces 1+ 1 ?do i make-piece loop ;

\ The date and time, from the clock of the computer. It shows them in decimal digits of
\ four bits, unless a bit in register 11 says otherwise.
: clock-register ( n -- n ) $70 port-c!  $71 port-c@ ;
: clock ( n -- n )
  clock-register  11 clock-register 4 and 0= if dup 4 rshift 10 * swap 15 and + then ;
: read-clock ( -- time date )
  begin 10 clock-register $80 and 0= until         \ while it does not change
  4 clock 11 lshift  2 clock 5 lshift or  0 clock 2/ or
  9 clock 20 + 9 lshift  8 clock 5 lshift or  7 clock or ;
\ It can still change between two of these numbers, so this reads it until nothing has.
: fat-time ( -- time date )
  alone { | time date }
  read-clock
  begin to date to time  read-clock  2dup date = swap time = and 0= while repeat ;

: set-contents { cluster bytes -- } \ of ITEM, in memory
  bytes item-bytes l!
  cluster item-cluster-low w!  cluster 16 rshift item-cluster-high w!
  fat-time dup item-used-date w!  item-date w!  item-time w! ;

\ The operations. Replacing a file needs room for both versions.

: open-parent ( path length -- name length )
  2dup last-part >r
  over r@ open-folder 0= abort" there is no folder of that name"
  r> /string ;
: check-item ( -- )
  item-folder? abort" that is a folder"
  item-kind c@ 1 and abort" that file is protected against changes" ;

0 value write-text  0 value write-bytes  false value replaces
: store-contents ( -- cluster )
  write-bytes cluster-bytes @ + 1- cluster-bytes @ /  dup need-clusters take-chain
  write-text write-bytes 2 pick ['] drive-write move-chain  commit ;
: fat-write ( text length path length -- )
  2swap to write-bytes to write-text
  write-bytes 0 $100000000 within 0= abort" a file on a FAT disk cannot have that size"
  open-parent 2dup find-item to replaces
  replaces if 2drop check-item else check-fat-name then
  1 +to disk-changes  forget-free-count
  replaces if item-cluster else make-entries 0 then          \ old
  store-contents write-bytes set-contents
  replaces if item 32 else item-start pieces 1+ 32 * end-bytes + then save-entries
  free-chain commit ;

: fat-delete ( path length -- )
  open-parent find-item 0= abort" there is no file of that name"  check-item
  1 +to disk-changes  forget-free-count
  item 32 + item-start ?do $e5 i c! 32 +loop
  item-start item 32 + over - save-entries
  item-cluster free-chain commit ;
