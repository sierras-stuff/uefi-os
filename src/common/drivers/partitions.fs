\ The partition table of UEFI, called GPT. Sector 1 says where it is, how many entries it has, and their
\ size. For old systems, the first sector has a table of the older kind, whose only entry has the kind $ee.

sector-bytes buffer: gpt-sector
 0 offset: part-kind                     \ 16 bytes, all 0 if the entry is not used
32 offset: part-first                    \ sectors
40 offset: part-last
: gpt? ( first-sector -- flag ) dup 510 + w@ $aa55 =  swap 450 + c@ $ee = and ;
: each-partition { n xt | entry start size known -- } \ of disk N. xt: entry n --
  gpt-sector sector-bytes 1 n drive-read
  gpt-sector 8 s" EFI PART" text= 0= if exit then
  gpt-sector 72 + @ to start  gpt-sector 84 + l@ to size
  \ An entry must not go over the end of a sector.
  size 128 = size 256 = or size 512 = or 0= if exit then
  gpt-sector 80 + l@ 128 min 0 ?do
    i size * sector-bytes /mod start +  swap gpt-sector + to entry
    \ Several entries share a sector, which is read only once. KNOWN is the one in memory, at first none.
    dup known = if drop else dup to known  gpt-sector sector-bytes rot n drive-read then
    entry part-kind @  entry part-kind 8 + @  or if entry n xt execute then
  loop ;

\ A partition can be a data disk (user/files/data.fs). It gets a number like a disk, so nothing else has to
\ know about it. The rest of the disk stays as protected as before.

\ Of this kind: EC6D0A7C-3E8E-4421-9EA5-208D6BC5D694, a random number that no other system uses.
$44213e8eec6d0a7c constant data-kind-start  $94d6c56b8d20a59e constant data-kind-end

: exactly? ( address text length -- flag ) drop @ swap @ = ;     \ for eight characters
: data-part { entry parent | first size -- first size true | false } \ if the entry is one of them
  entry part-kind @ data-kind-start <>  entry part-kind 8 + @ data-kind-end <> or if false exit then
  entry part-first @ to first  entry part-last @ 1+ first - to size
  \ A damaged table must not lead to other parts of the disk, or past its end.
  first 34 <  size 1 < or  first parent drive-size >= or  size parent drive-size first - > or if false exit then
  first size true ;

export gpt? each-partition part-first
