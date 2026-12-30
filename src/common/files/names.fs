\ Names of files. One like "1:docs/first.txt" says on which disk the file is. Without a disk, as in
\ "letter", it is on the data disk, which has no folders and a format of its own (user/files/catalog.fs). If
\ there is no such disk, it is in the shared folder.

: main-disk ( -- text length ) data-drive 0< if s" shared:" else s" data:" then ;
: data-name? { name length -- flag }
  data-drive 0< if false exit then
  name length [char] : first-of dup length = if drop true exit then
  1+ name swap main-disk text= ;
: without-disk ( name length -- name length )
  2dup [char] : scan if 1+ -rot + over - else drop then ;

\ Without the disk if that is the main one, so that a file has the same name everywhere.
: plain-name ( name length -- name length )
  alone { name length }
  name length [char] : scan nip 0= if name length exit then
  name length data-name? if name length without-disk exit then
  name length fat-path  on-shared? data-drive 0< and 0= if 2drop name length then ;
: check-name ( name length -- name length )
  plain-name  dup 0= abort" a file needs a name"
  dup max-path > abort" that name is too long" ;
: can-change? ( name length -- flag ) \ whether its disk allows that
  alone 2dup data-name? if 2drop data-drive else fat-path 2drop volume-drive @ then drive-writable? ;
: check-writable ( name length -- name length )
  alone 2dup can-change? 0= abort" that disk can only be read; see allow-writing"
  2dup data-name? if exit then
  fat-copies @ 0= abort" this kind of FAT disk can only be read" ;
