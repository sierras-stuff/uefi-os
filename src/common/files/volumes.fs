\ The volumes of FAT disks. Only the server for files reads what is on a disk, so it is asked for them.

: volumes ( -- volumes n ) \ in the answer, where they stay until the next request
  0 s" " files-volumes ask-files { text length n }
  n listed-volume-size * length <> abort" the list of volumes is damaged"  text n ;
: each-volume ( xt -- ) \ xt: volume n --. It must not use files or other servers.
  { xt | volume }
  volumes swap to volume
  0 ?do volume i xt execute  listed-volume-size +to volume loop ;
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
