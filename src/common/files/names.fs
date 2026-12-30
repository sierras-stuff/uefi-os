\ Names of files. One like "1:docs/first.txt" says on which disk the file is. Without a disk, as in
\ "docs/first.txt", it is in the shared folder.

\ The data disk has no folders, and its own format (user/files/catalog.fs). Names on it begin with "data:".
: data-name? { name length -- flag }
  data-drive 0<  length 5 < or if false else name 5 s" data:" text= then ;
: without-disk ( name length -- name length ) [char] : split 2drop ;

\ Without the disk if that is the shared one, so that a file has the same name everywhere.
: plain-name ( name length -- name length )
  alone { name length }
  name length [char] : scan nip 0= name length data-name? or if name length exit then
  name length fat-path  on-shared? 0= if 2drop name length then ;
: check-name ( name length -- name length )
  plain-name  dup 0= abort" a file needs a name"
  dup max-path > abort" that name is too long" ;
: can-change? ( name length -- flag ) \ whether its disk allows that
  alone 2dup data-name? if 2drop data-drive else fat-path 2drop volume-drive @ then drive-writable? ;
: check-writable ( name length -- name length )
  alone 2dup can-change? 0= abort" that disk can only be read; see allow-writing"
  2dup data-name? if exit then
  fat-copies @ 0= abort" this kind of FAT disk can only be read" ;
