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

: check-changeable ( drive flag -- ) \ The flag says whether this kind of disk can be changed at all.
  swap drive-writable? 0= abort" that disk can only be read; see allow-writing"
  0= abort" this kind of FAT disk can only be read" ;
