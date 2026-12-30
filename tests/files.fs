\ Files and the disk. The disk for the tests has 1 MiB, so that it can get full.

\ Writing and reading. Names are the same in small and capital letters, and a file can
\ be empty.
: text$ s" The quick brown fox" ;
T{ text$ s" fox" write-file s" FOX" read-file 2dup text$ text= -rot free-file -> true }T
T{ s" " s" empty" write-file s" empty" read-file dup -rot free-file -> 0 }T

\ A file larger than the buffer of the disk driver, and not a round number.
create big 200003 allot
: fill-big 200003 0 do i 7 * i 8 rshift xor big i + c! loop ; fill-big
T{ big 200003 s" big" write-file s" big" read-file 2dup big 200003 text= -rot free-file -> true }T

\ Replacing a file, and using the space of deleted ones again. The disk has room
\ for five of these.
: replace 10 0 do i big ! big 200003 s" big" write-file loop ; replace
T{ s" big" read-file over @ -rot free-file -> 9 }T
T{ big 200003 s" big5" write-file big 200003 s" big2" write-file big 200003 s" big3" write-file big 200003 s" big4" write-file s" big4" file-exists? -> true }T
big 200003 s" big6" write-file
\ expect: error: the disk is full
T{ s" big6" file-exists? s" big" file-exists? -> false true }T
delete big2
delete big3
delete big4
delete big5
T{ s" big3" file-exists? -> false }T

\ Names that are missing or not allowed, and more files than there is room for
view missing
\ expect: error: there is no file of that name
text$ s" " write-file
\ expect: error: a file needs a name of 1 to 47 characters
: many 200 0 do s" x" i n>text write-file loop ; many
\ expect: error: there are too many files
: clean 200 0 do i n>text file-exists? if i n>text delete-file then loop ; clean

\ Places that the disk does not have
0 1 disk-size disk-read
\ expect: error: cannot read from the disk

\ A checksum finds damage. This changes a file behind the back of the file system.
s" oops" s" bad" write-file
look-inside s" oopz" s" bad" existing entry-start l@ disk-write forth
view bad
\ expect: error: the file is damaged
delete bad

\ Leave the space to other tests.
delete fox
delete empty
delete big
