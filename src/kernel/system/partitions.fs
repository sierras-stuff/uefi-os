\ What is on a disk: whether the OS may write to it, and whether a part of it is a data disk.

\ ---- The partition table of UEFI, called GPT. Sector 1 says where it is, how many entries it has, and their
\ size. For old systems, the first sector has a table of the older kind, whose only entry has the kind $ee.

sector-bytes buffer: gpt-sector
 0 offset: part-kind                     \ 16 bytes, all 0 if the entry is not used
32 offset: part-first                    \ sectors
40 offset: part-last
: gpt? ( first-sector -- flag ) dup 510 + w@ $aa55 =  swap 450 + c@ $ee = and ;
: each-partition { n xt | entry start size -- } \ of disk N. xt: entry n --
  gpt-sector sector-bytes 1 n drive-read
  gpt-sector 8 s" EFI PART" text= 0= if exit then
  gpt-sector 72 + @ to start  gpt-sector 84 + l@ to size
  \ An entry must not go over the end of a sector.
  size 128 = size 256 = or size 512 = or 0= if exit then
  gpt-sector 80 + l@ 128 min 0 ?do
    i size * sector-bytes /mod swap gpt-sector + to entry
    gpt-sector sector-bytes rot start + n drive-read
    entry part-kind @  entry part-kind 8 + @  or if entry n xt execute then
  loop ;

\ ---- A partition can be a data disk (user/files/data.fs). It gets a number like a disk, so nothing else has to
\ know about it. The rest of the disk stays as protected as before.

\ Of this kind: EC6D0A7C-3E8E-4421-9EA5-208D6BC5D694, a random number that no other system uses.
$44213e8eec6d0a7c constant data-kind-start  $94d6c56b8d20a59e constant data-kind-end

: run-partition { command sector count n -- ok? }
  command  sector n drive drive-memory @ +  count  n drive drive-port @  run-command ;
\ The same place on the whole disk
: on-whole-disk ( sector n -- sector n )
  begin dup drive drive-runner @ ['] run-partition = while
    drive dup drive-memory @ swap drive-port @ >r + r>
  repeat ;
: exactly? ( address text length -- flag ) drop @ swap @ = ;     \ for eight characters
: marked-data? { n -- flag }
  disk-read 0 1 n run-command if drive-buffer 3 + s" UEFIOSDB" exactly? else false then ;
: data-part { entry parent | first size -- first size true | false } \ if the entry is one of them
  entry part-kind @ data-kind-start <>  entry part-kind 8 + @ data-kind-end <> or if false exit then
  entry part-first @ to first  entry part-last @ 1+ first - to size
  \ A damaged table must not lead to other parts of the disk, or past its end.
  first 34 <  size 1 < or  first parent drive-size >= or  size parent drive-size first - > or if false exit then
  first size true ;
: fill-part { first size parent | new -- } \ as the disk with the number DRIVES
  drives drive to new  0 new drive-server !
  ['] run-partition new drive-runner !  parent new drive-port !
  first new drive-memory !  size new drive-sectors !  true new drive-allowed ! ;
: add-partition { entry parent -- }
  data-drive 0< 0=  drives max-drives = or if exit then
  entry parent data-part 0= if exit then  parent fill-part
  drives marked-data? if drives to data-drive  1 +to drives then ;

\ ---- A driver that has found a disk fills in number DRIVES of the table and calls this. Whole disks with one of
\ two marks can be written. The format has room for a name in front of what describes the disk.

: add-drive { | n new -- ok? } \ if it can be read
  drives to n  n drive to new  false new drive-allowed !  0 new drive-server !
  disk-read 0 1 n run-command 0= if false exit then
  1 +to drives
  drive-buffer 3 + s" UEFIOSRW" exactly? if
    true new drive-allowed !  shared-drive 0< if n to shared-drive then
  then
  drive-buffer 3 + s" UEFIOSDB" exactly? if
    true new drive-allowed !  data-drive 0< if n to data-drive then
  then
  drive-buffer gpt? if n ['] add-partition ['] each-partition catch if 2drop then then
  true ;

: partition? ( n -- flag ) drive drive-runner @ ['] run-partition = ;
: show-drives ( -- )
  ." disks: " 0 drives 0 ?do i partition? 0= if 1+ then loop .
  data-drive 0< 0= if data-drive partition? if ." and a data partition" then then  cr ;

export gpt? each-partition part-first
