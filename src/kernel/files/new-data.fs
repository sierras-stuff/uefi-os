\ The command that creates a data disk. This erases what was there, so it has to be hard to choose the wrong place.
\ A second data disk would not be used, or hide the first one, so there is only one. The server for files looks at the
\ disks and writes to the new one (user/files/new-data.fs).

: get-places ( -- ) \ The list from the server goes to the one of the kernel.
  0 s" " files-places ask-files { list length n }
  n 0 most-places 1+ within  n place-size * length = and 0= abort" the list of places is damaged"
  list 0 nth-place length move  n to place-count ;

: .place { place -- }
  place place-first @ if ." a partition on " then
  place place-drive @ drive drive-kind @ case
    sata-disk of ." a SATA disk" endof
    usb-disk  of ." a USB disk" endof
    ." an NVMe disk"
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

: ask-to-format ( -- ) 0 s" " files-format ask-files 2drop drop ;
: use-place ( place -- )
  alone { place | before n }
  drives to before  place place-drive @ to n
  place place-first @ if
    drives max-drives = abort" there are too many disks"
    place place-first @ place place-sectors @ n  drives to n  add-disk-part
  then
  finish-files
  n to data-drive  true n drive drive-allowed !
  file-server stop-server                \ It has copies of these values, and gets new ones when it starts.
  ['] ask-to-format catch
  dup if false n drive drive-allowed !  -1 to data-drive  before to drives  file-server stop-server then
  throw ;

: create-data-disk ( "number" "erase" -- )
  parse-name parse-name { text length word size | n }
  data-drive 0< 0= abort" there is a data disk already"
  get-places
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
