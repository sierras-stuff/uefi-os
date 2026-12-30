\ Files with names that have no disk. They are in the shared folder. fat.fs and fat-write.fs test the
\ format.

\ Writing and reading. Names are the same in small and capital letters, and a file can
\ be empty.
: text$ s" The quick brown fox" ;
T{ text$ s" fox" write-file s" FOX" read-file 2dup text$ text= -rot free-file -> true }T
T{ s" " s" empty" write-file s" empty" read-file dup -rot free-file -> 0 }T

\ A file larger than the buffer of the disk driver, and not a round number.
create big 200003 allot
: fill-big 200003 0 do i 7 * i 8 rshift xor big i + c! loop ; fill-big
T{ big 200003 s" big" write-file s" big" read-file 2dup big 200003 text= -rot free-file -> true }T

\ Replacing a file
: replace 10 0 do i big ! big 200003 s" big" write-file loop ; replace
T{ s" big" read-file over @ -rot free-file -> 9 }T

\ The disk can also be named, and in a folder, too. SAVE and the editor then use the shorter name, so
\ that a file has only one.
T{ s" shared:fox" file-exists? text$ s" docs/fox" write-file s" shared:docs/fox" file-exists? -> true true }T
file-words internals
T{ s" shared:docs/fox" check-name s" docs/fox" text= s" 1:efi" check-name s" 1:efi" text= -> true true }T
\ The same in a process
: shorter? s" shared:docs/fox" check-name s" docs/fox" text= if cr ." shorter" cr then ;
safely shorter?
\ expect: shorter
default-words
delete shared:docs/fox
T{ s" docs/fox" file-exists? -> false }T

\ Names that are missing or not allowed
view missing
\ expect: error: there is no file of that name
text$ s" " write-file
\ expect: error: a file needs a name
view nowhere:fox
\ expect: error: there is no disk of that name

\ Without a shared folder, a name needs a disk. The server that reads files has a copy of this value.
look-inside
shared-drive constant the-drive  -1 to shared-drive  file-server stop-server
view fox
\ expect: error: there is no shared folder; begin the name with a disk, as in 1:
the-drive to shared-drive  file-server stop-server
T{ s" fox" file-exists? -> true }T
default-words

delete fox
delete empty
delete big
