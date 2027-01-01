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
