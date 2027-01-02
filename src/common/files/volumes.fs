\ The volumes of FAT disks. Only the server for files reads what is on a disk, so it is asked for them.

\ Takes a list that can have several parts.
: take-list { size kind memory | text length next count -- n }
  0 to next  0 to count
  begin
    next 1 s" " kind ask-files to next to length to text
    length size mod abort" that list is damaged"
    text  count size * length + memory need-memory count size * +  length move
    length size / +to count
    next if next count <> abort" that list is damaged" then
  next 0= until count ;
memory: volume-list
: volumes ( -- volumes n ) \ They stay there until this is called again.
  listed-volume-size files-volumes volume-list take-list  volume-list memory-at @ swap ;
: each-volume ( xt -- ) \ without those of removed disks. xt: volume n --. It must not use files or other servers.
  alone { xt | volume }
  volumes swap to volume
  0 ?do  volume listed-sectors @ if volume i xt execute then  listed-volume-size +to volume loop ;
: volume-of ( name length -- volume ) \ the one that a name with a disk refers to
  0 -rot files-volume ask-files drop  listed-volume-size <> abort" the server did not describe the disk" ;
: disk-name { volume n -- text length }
  volume listed-label c@ if volume listed-label count else n 1+ n>text then ;

\ The disk that the system started from has files of the system, such as the documentation. Its label can be anything, so programs
\ ask for its name.
: find-system ( -- n | -1 ) \ the number of its volume, from 0
  volumes { volume n }
  n 0 ?do  volume listed-system? @ if i exit then  listed-volume-size +to volume loop  -1 ;
: system-disk ( -- text length ) \ as in "1" or "UEFI-OS"
  find-system dup 0< abort" the disk that the system started from was not found"
  dup listed-volume-size * volume-list memory-at @ +  swap disk-name ;
create system-path max-path 1+ allot     \ for the last name that was asked for
: on-system ( name length -- path length ) \ "doc/index.html" becomes "UEFI-OS:doc/index.html"
  dup max-path 16 - > abort" that name is too long"
  { name length }
  system-disk system-path place-text  [char] : system-path append-char  name length system-path append-text
  system-path count ;
: on-system? ( path length -- flag ) \ whether this is a name as ON-SYSTEM makes it
  { path length | disk size }
  find-system 0< if false exit then
  system-disk to size to disk
  length size > if path size disk size text=  path size + c@ [char] : = and else false then ;
export system-disk on-system

\ Without the disk if that is the main one, so that a file has the same name everywhere.
: plain-name ( name length -- name length )
  alone { name length }
  name length [char] : scan nip 0= if name length exit then
  name length data-name? if name length without-disk exit then
  name length volume-of listed-shared? @  data-drive 0< and if name length without-disk else name length then ;
: check-name ( name length -- name length )
  plain-name  dup 0= abort" a file needs a name"
  dup max-path > abort" that name is too long" ;
: can-change? ( name length -- flag ) \ whether its disk allows that
  alone 2dup data-name? if 2drop data-drive else volume-of listed-drive @ then drive-writable? ;
: check-writable ( name length -- name length )
  alone 2dup data-name? if data-drive true else
    2dup volume-of dup listed-drive @ swap listed-changeable? @
  then check-changeable ;
