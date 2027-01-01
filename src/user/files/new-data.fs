\ Where a data disk can be created, and creating it. The command is in kernel/files/new-data.fs, as only the kernel can
\ add a disk and allow changes to it. There are only two kinds of places: disks without any data, and partitions of the
\ kind that no other system uses.

64 1024 * constant zeros-bytes
zeros-bytes buffer: zeros
: zeros-only? { first count n | part -- flag } \ whether these sectors have nothing else
  begin count while
    count zeros-bytes sector-bytes / min to part
    zeros part sector-bytes * first n drive-read
    zeros part sector-bytes * 0 count-char part sector-bytes * <> if false exit then
    part +to first  part negate +to count
  repeat true ;
\ Each system has something in the first MiB of a disk or partition that it uses, or in the last one.
: unused? { first count n -- flag }
  first mega-sectors n zeros-only? if first count + mega-sectors - mega-sectors n zeros-only? else false then ;

: add-place { first count n | place -- }
  place-count most-places =  count 2 mega-sectors * < or if exit then
  place-count nth-place to place
  n place place-drive !  first place place-first !  count place place-sectors !
  first count n unused? place place-empty !
  \ A disk that is not empty can belong to any system.
  first 0<> place place-empty @ or if 1 +to place-count then ;
: add-part-place ( entry n -- ) dup >r data-part if r> add-place else r> drop then ;
sector-bytes buffer: place-sector
: find-places-on { n -- }
  place-sector sector-bytes 0 n drive-read
  place-sector gpt? if n ['] add-part-place each-partition else 0 n drive-size n add-place then ;
: find-new-places ( -- )
  0 to place-count
  drives 0 ?do                           \ A broken disk must not hide the others.
    i ['] find-places-on catch dup changed-code = if throw then  if drop then
  loop ;

\ There is a byte in memory for each block, so there has to be a limit.
256 1024 * 256 * constant most-blocks    \ 256 GiB
: erase-catalog { | sector end part -- } \ Old records must not look like new ones.
  zeros zeros-bytes erase
  contents-start block-bytes * sector-bytes / to end
  begin sector end < while
    end sector - zeros-bytes sector-bytes / min to part
    zeros part sector-bytes * sector data-drive drive-write  part +to sector
  repeat ;
\ The kernel sets DATA-DRIVE before it asks for this. Any process can send the request, so it must not erase a data disk.
: make-empty ( -- )
  data-drive 0< abort" there is no data disk"
  a-sector sector-bytes 0 data-drive drive-read
  a-sector first-mark 8 s" UEFIOSDB" text= abort" there is a data disk already"
  data-drive drive-size sector-bytes * block-bytes / most-blocks min to disk-blocks
  disk-blocks area-size-for to area-blocks
  erase-catalog write-empty ;
