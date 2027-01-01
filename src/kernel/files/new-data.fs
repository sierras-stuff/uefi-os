\ Creating a data disk (user/files/data.fs). This erases what was there, so it has to be hard to choose the
\ wrong place. There are only two kinds of places: disks without any data, and partitions of the kind that
\ no other system uses. A second data disk would not be used, or hide the first one, so there is only one.

structure
  cell: place-drive                      \ the number of the disk
  cell: place-first                      \ where the partition begins, or 0 for the whole disk
  cell: place-sectors
  cell: place-empty
end-structure place-size
16 constant most-places
most-places place-size table: nth-place
0 value place-count

2048 constant mega-sectors               \ a MiB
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
  drives 0 ?do i ['] find-places-on catch if drop then loop ;       \ A broken disk must not hide the others.

: .place { place -- }
  place place-first @ if ." a partition on " then
  place place-drive @ drive drive-runner @ case
    ['] run-sata     of ." a SATA disk" endof
    ['] run-served   of ." a SATA disk" endof
    ['] run-usb-disk of ." a USB disk" endof
    ['] run-nvme     of ." an NVMe disk" endof
    ." a disk"
  endcase ;
: show-places ( -- )
  cr place-count 0= if
    ." There is no empty disk, and no partition for a data disk." cr exit
  then
  place-count 0 do
    i 1+ 3 .r  i nth-place place-sectors @ mega-sectors / 9 .r ."  MiB  " i nth-place .place
    i nth-place place-empty @ if ." , empty" else ." , with other data" then cr
  loop
  ." To use one, enter create-data-disk and its number." cr ;

\ The server has a byte in memory for each block, so there has to be a limit.
256 1024 * 256 * constant most-blocks    \ 256 GiB
: erase-catalog { | sector end part -- } \ Old records must not look like new ones.
  zeros zeros-bytes erase
  contents-start block-bytes * sector-bytes / to end
  begin sector end < while
    end sector - zeros-bytes sector-bytes / min to part
    zeros part sector-bytes * sector data-drive drive-write  part +to sector
  repeat ;
: make-empty ( -- ) \ on DATA-DRIVE
  data-drive drive-size sector-bytes * block-bytes / most-blocks min to disk-blocks
  disk-blocks area-size-for to area-blocks
  erase-catalog write-empty ;
: use-place ( place -- )
  alone { place | before n }
  drives to before  place place-drive @ to n
  place place-first @ if
    drives max-drives = abort" there are too many disks"
    place place-first @ place place-sectors @ n fill-part  drives to n  1 +to drives
  then
  finish-files
  n to data-drive  true n drive drive-allowed !
  ['] make-empty catch
  dup if false n drive drive-allowed !  -1 to data-drive  before to drives then
  file-server stop-server                \ It has copies of these values, and gets new ones when it starts.
  throw ;

: create-data-disk ( "number" "erase" -- )
  parse-name parse-name { text length word size | n }
  data-drive 0< 0= abort" there is a data disk already"
  find-new-places
  length 0= if show-places exit then
  text length whole-number 0= if 0 then to n
  n 1 place-count 1+ within 0= abort" there is no such place; create-data-disk without a number lists them"
  word size s" erase" text= 0= if
    cr ." This erases all " n 1- nth-place place-sectors @ mega-sectors / . ." MiB of " n 1- nth-place .place ." ." cr
    ." To do that, enter create-data-disk " n . ." erase" cr exit
  then
  n 1- nth-place use-place
  cr ." The data disk is ready. Names without a disk now mean files there." cr ;

export create-data-disk
