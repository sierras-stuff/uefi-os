\ Changing FAT disks, on those that fat.fs reads. When all tests have run, "make test" looks
\ at the same disks with tools/check-disks.py, which finds damage that is not visible here,
\ and compares the files that this leaves there.
new
create the-line 100 allot  variable the-size
: reads? ( name length text length -- flag )
  2swap read-file 2dup 100 min dup the-size ! the-line swap move free-file
  the-line the-size @ text= ;
: sum-of ( name length -- checksum size ) read-file 2dup checksum -rot dup >r free-file r> ;
create big 200003 allot
: fill-big 200003 0 do i 7 * i 8 rshift xor big i + c! loop ; fill-big
big 200003 checksum constant big-sum

\ Nothing can be written before somebody allows it, not even with the words below.
s" x" s" 2:new.txt" write-file
\ expect: error: that disk can only be read; see allow-writing
delete 2:kind.txt
\ expect: error: that disk can only be read; see allow-writing
create a-sector 512 allot
a-sector 512 100 2 drive-write
\ expect: error: cannot write to that disk
allow-writing nowhere:
\ expect: error: there is no disk of that name
allow-writing nowhere
\ expect: error: there is no disk of that name
allow-writing 2:
allow-writing sixteen:
allow-writing 4:
disks
\ expect:     1440 KiB  2: or TWELVE: (can be changed)
a-sector 512 2 drive-size 2 drive-write
\ expect: error: cannot write to that disk

\ EVERYWHERE runs a word for the three kinds of disks, and tells whether it was true for all.
create a-path 300 allot
: on ( disk name length -- path length ) \ 2 and "kind.txt" make "2:kind.txt"
  dup >r a-path 2 + swap move  [char] 0 + a-path c!  [char] : a-path 1+ c!  a-path r> 2 + ;
: everywhere ( xt -- flag ) \ xt: disk -- flag
  >r 2 r@ execute  3 r@ execute and  4 r> execute and ;

\ New files: one with a short name, an empty one, and a large one
: new-short ( disk -- flag )
  >r s" Hello" r@ s" HELLO.TXT" on write-file  r> s" hello.txt" on s" Hello" reads? ;
T{ ' new-short everywhere -> true }T
: new-empty ( disk -- flag )
  >r s" " r@ s" NOTHING" on write-file  r> s" nothing" on sum-of nip 0= ;
T{ ' new-empty everywhere -> true }T
: new-big ( disk -- flag )
  >r big 200003 r@ s" copy of big.bin" on write-file
  r> s" copy of big.bin" on sum-of 200003 = swap big-sum = and ;
T{ ' new-big everywhere -> true }T

\ Long names. The short names that belong to them have to differ. One of 13 characters
\ fills its piece, so that no zero follows, and the longest needs 20 pieces.
: long-names ( disk -- flag )
  >r s" one" r@ s" Letter to one.text" on write-file  s" two" r@ s" Letter to two.text" on write-file
  s" 13" r@ s" thirteen.char" on write-file  s" .x" r@ s" .hidden" on write-file
  r@ s" letter to one.text" on s" one" reads?  r@ s" LETTER~2.TEX" on s" two" reads? and
  r@ s" thirteen.char" on s" 13" reads? and  r> s" .hidden" on s" .x" reads? and ;
T{ ' long-names everywhere -> true }T
create endless 250 allot  endless 250 char n fill
: longest ( disk -- flag )
  >r s" longest" r@ endless 250 on write-file  r> endless 250 on s" longest" reads? ;
T{ ' longest everywhere -> true }T

\ Replacing a file with a longer and a shorter one. The name stays as it was.
: replaced ( disk -- flag )
  >r big 5000 r@ s" lower.txt" on write-file  r@ s" lower.txt" on sum-of nip 5000 =
  s" short" r@ s" LOWER.TXT" on write-file  r> s" lower.txt" on s" short" reads? and ;
T{ ' replaced everywhere -> true }T
folder 2:
\ expect:        5 lower.txt

\ In a folder inside another, and so many that the folder needs more clusters
: deeper ( disk -- flag )
  >r s" Dear writer" r@ s" docs/letters/second.txt" on write-file
  r@ s" docs/letters/second.txt" on s" Dear writer" reads?
  r> s" docs/letters/first.txt" on file-exists? and ;
T{ ' deeper everywhere -> true }T
create a-name 40 allot  0 a-name c!
: add ( text length -- ) dup >r a-name count + swap move  a-name c@ r> + a-name c! ;
: numbered ( n -- text length ) 0 a-name c!  s" docs/number " add  n>text add  s"  of many" add  a-name count ;
: write-many ( disk -- ) 100 0 do i n>text  2 pick i numbered on write-file loop drop ;
: check-many ( disk -- flag ) true 100 0 do over i numbered on  i n>text reads? and loop nip ;
: many ( disk -- flag ) dup write-many check-many ;
T{ ' many everywhere -> true }T

\ Deleting. The space can be used again, or this would fill the smallest disk. Files
\ around the deleted one stay, and a new file fits into the place of its entries.
: delete-many ( disk -- ) 100 1 do dup i numbered on delete-file loop drop ;
: deleted ( disk -- flag )
  >r r@ delete-many  r@ 50 numbered on file-exists? 0=  r@ 0 numbered on s" 0" reads? and
  r@ s" docs/letters/first.txt" on file-exists? and
  s" again" r@ s" docs/again" on write-file  r> s" docs/again" on s" again" reads? and ;
T{ ' deleted everywhere -> true }T
: refill 12 0 do i big ! big 200003 s" 2:again" write-file loop ; refill
T{ s" 2:again" read-file over @ -rot free-file -> 11 }T
0 big ! fill-big
delete 2:again
delete "3:docs/number 0 of many"
T{ s" 3:docs/number 0 of many" file-exists? -> false }T

\ A full disk refuses, and what was there stays. The space comes back.
: full ( n -- disk name length ) 2 0 a-name c! s" full" add  swap n>text add  a-name count ;
: fill-disk 20 0 do big 200003 i full on write-file loop ;
fill-disk
\ expect: error: the disk is full
: remove-full ( -- n ) 0 20 0 do i full on file-exists? if i full on delete-file 1+ then loop ;
T{ remove-full 0> s" 2:copy of big.bin" sum-of -> true big-sum 200003 }T
big 200003 s" 2:again" write-file
T{ s" 2:again" sum-of -> big-sum 200003 }T
delete 2:again

\ The outermost folder has a fixed size, except on FAT32.
: fill-folder 300 0 do s" x" i full on write-file loop ;
: remove-all 300 0 do i full on file-exists? if i full on delete-file then loop ;
fill-folder
\ expect: error: the folder is full
remove-all
T{ 0 full on file-exists? s" 2:kind.txt" file-exists? -> false true }T

\ Names that the format does not have, and places where no file can be
s" x" s" 2:what?" write-file
\ expect: error: that name has characters that a FAT disk does not allow
s" x" s" 2:dot." write-file
\ expect: error: a name on a FAT disk cannot end in a dot or a blank
s" x" s" 2:docs/" write-file
\ expect: error: a file needs a name
s" x" s" 2:nowhere/x" write-file
\ expect: error: there is no folder of that name
s" x" s" 2:docs" write-file
\ expect: error: that is a folder
delete 2:docs
\ expect: error: that is a folder
delete 2:nothing-there
\ expect: error: there is no file of that name
s" x" s" 2:fixed.txt" write-file
\ expect: error: that file is protected against changes
delete 2:fixed.txt
\ expect: error: that file is protected against changes

\ The text can be in the memory of N>TEXT, which must not be used for the short name.
T{ 4321 n>text s" 2:number of the day" write-file s" 2:number of the day" s" 4321" reads? -> true }T

\ A file that is damaged can be deleted.
delete 2:short
T{ s" 2:short" file-exists? -> false }T

\ The other words for files. COPY keeps the name if it gets only a disk or a folder.
s" from our disk" s" mine" write-file
copy mine 3:
copy mine 4:docs/
copy mine "2:My Copy"
T{ s" 3:mine" s" from our disk" reads? s" 4:docs/mine" s" from our disk" reads? -> true true }T
folder 2:
\ expect:       13 My Copy
copy mine 3:
\ expect: error: that file exists already
copy 2:kind.txt 4:
\ expect: error: that file exists already
delete mine
new
: something 123 ;
save 2:docs/program.fs
: more something 1+ ;
save
new
load 2:docs/program.fs
T{ more -> 124 }T
new
delete 2:docs/program.fs
look-inside
false to ed-separate  ed-init           \ see tests/editor.fs
s" 2:My Copy" ed-open
s" , changed" ed-length to ed-cursor ed-insert ed-store
\ Saving completes the last line.
T{ s" from our disk, changed" nip 1+ ed-length = ed-changed -> true false }T
T{ s" 2:my copy" sum-of nip ed-length = -> true }T
true to ed-separate
forth new

\ The date comes from the clock: this century, and a real month and day
look-inside
T{ fat-time 9 rshift 1980 + 2025 2100 within swap 11 rshift 24 < -> true true }T
T{ fat-time nip dup 5 rshift 15 and 1 13 within swap 31 and 1 32 within -> true true }T
new

\ The disk with the shared folder needs no permission. "make test" looks whether these
\ changes have arrived in the folder.
T{ s" shared:docs/read me.txt" s" from outside" reads? -> true }T
s" from inside" s" shared:docs/New File.txt" write-file
s" changed" s" shared:change me" write-file
delete "shared:delete me"
big 200003 s" shared:big" write-file
T{ s" shared:big" sum-of s" shared:docs/new file.txt" s" from inside" reads? -> big-sum 200003 true }T
