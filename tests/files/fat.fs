\ Reading FAT disks. tools/testing/make-fat.py has made three, one for each kind of the format and of
\ the partition table, and explains what is on them. Disk 1 is the one that the computer started from,
\ which tools/make-boot.py has made.
new

\ They have a number, and a name that can be used as well.
disks
\ expect:     1440 KiB  2: or TWELVE:
\ expect:    10000 KiB  3: or SIXTEEN:
\ expect:    35000 KiB  4: or THIRTYTWO:

\ READS? tells whether a file has exactly this line.
create the-line 100 allot  variable the-size
: reads? ( name length text length -- flag )
  2swap read-file 2dup 100 min dup the-size ! the-line swap move free-file
  the-line the-size @ 1- text= ;
T{ s" 2:kind.txt" s" This is FAT12." reads? -> true }T
T{ s" 3:kind.txt" s" This is FAT16." reads? -> true }T
T{ s" ThirtyTwo:KIND.TXT" s" This is FAT32." reads? -> true }T

\ A larger file whose clusters are not in order, and the same bytes made here. On disk
\ 2, its chain is in more than one part of the table. Numbers of 12 bits can lie across
\ the boundary between two parts.
create big 200003 allot
: fill-big 200003 0 do i 7 * i 8 rshift xor big i + c! loop ; fill-big
: sum-of ( name length -- checksum size ) read-file 2dup checksum -rot dup >r free-file r> ;
big 200003 checksum constant big-sum
T{ s" 2:big.bin" sum-of -> big-sum 200003 }T
T{ s" 3:big.bin" sum-of -> big-sum 200003 }T
T{ s" 4:big.bin" sum-of -> big-sum 200003 }T
T{ s" 2:empty" sum-of nip -> 0 }T

\ The disk that the OS started from has the kernel. Programs for UEFI start with MZ.
T{ s" 1:efi/boot/bootx64.efi" read-file over w@ -rot free-file -> $5a4d }T

\ The loader has read the files of Forth from that disk. INCLUDE can load such a file again.
\ If it cannot, it says where the error is, and nothing of the file stays open.
file-words internals
T{ find-system -> 0 }T
T{ system-disk s" UEFI-OS" text= s" doc/index.html" on-system s" UEFI-OS:doc/index.html" text= -> true true }T
T{ s" uefi-os:doc" on-system? s" UEFI-OS" on-system? s" 2:doc" on-system? s" " on-system? -> true false false false }T
T{ s" forth/load.fs" on-system file-exists? -> true }T
\ It is recognised by its first sector, so a copy of the files on another disk does not matter.
T{ system-mark 0<> volume-list memory-at @ dup listed-system? @ swap listed-volume-size + listed-system? @ -> true true false }T
include nothing.fs
\ expect: error: nothing.fs is not in the folder forth
create wrong 10 c, char 1 c, 10 c, 10 c, char n c, char o c, char ! c, 10 c, char 2 c,
: tell-bad-line ( text length -- ) 2dup ['] evaluate catch drop 2drop false to place-told s" some.fs" tell-place ;
wrong 9 tell-bad-line
\ expect: error: no! is not defined
\ expect: in forth/some.fs, line 4
\ Empty comments, with both kinds of line ends, count as one line each.
create lone char \ c, 10 c, char \ c, 13 c, 10 c, char o c, char h c, char ! c, 10 c, char 2 c,
lone 10 tell-bad-line
\ expect: error: oh! is not defined
\ expect: in forth/some.fs, line 3
default-words

\ Names: long ones, small letters, and those that are not ASCII. A leftover of a long name
\ does not count, and neither does a deleted file. The short name works as well.
folder 4:
\ expect:       12 A name with more than twenty-six characters.text
\ expect:       14 lower.txt
\ expect:       10 Gr??e.txt
\ expect:        8 RENAMED.TXT
\ expect:          Many files/
view "2:A name with more than twenty-six characters.text"
\ expect: a long name
T{ s" 2:anamew~1.tex" s" a long name" reads? -> true }T
T{ s" 2:not my name.txt" file-exists? s" 2:renamed.txt" file-exists? -> false true }T
T{ s" 2:eleted.txt" file-exists? s" 2:thirtytwo" file-exists? -> false false }T

\ Folders in folders, and one that needs several clusters
T{ s" 3:docs/letters/first.txt" s" Dear reader" reads? -> true }T
T{ s" 2:many files/149.txt" s" 149" reads? s" 4:/MANYFI~1//0.txt" s" 0" reads? -> true true }T
variable counted
: count-it ( name length size folder? -- ) 2drop 2drop 1 counted +! ;
T{ 0 counted ! s" 2:many files" ' count-it each-file counted @ -> 150 }T
T{ 0 counted ! s" 4:many files/" ' count-it each-file counted @ -> 150 }T

\ A file is not a folder, and the other way round.
T{ s" 2:docs" file-exists? s" 2:kind.txt/x" file-exists? s" 2:docs/x" file-exists? -> false false false }T
view 2:docs
\ expect: error: there is no file of that name
folder 2:kind.txt
\ expect: error: there is no folder of that name
folder shared:nowhere
\ expect: error: there is no folder of that name
view 9:kind.txt
\ expect: error: there is no disk of that number

\ Damage: a chain that is shorter than the file, and one that is a circle
view 2:short
\ expect: error: the file is damaged
view 4:short
\ expect: error: the file is damaged
folder 3:circle
\ expect: error: the folder is damaged
view 2:kind.txt
\ The memory for them is given back. The server may need another page table for the memory that it shares, depending on
\ where this is, so the number of free pages can differ a little. After four rounds, a page lost in each would show.
: try-line ( text length -- ) ['] evaluate catch if 2drop then ;
: one-round ( -- ) s" view 2:short" try-line  s" view 4:short" try-line  s" folder 3:circle" try-line  s" view 2:kind.txt" try-line ;
variable pages-before  pages-free pages-before !
\ expect: error: the file is damaged
\ expect: error: the file is damaged
\ expect: error: the folder is damaged
one-round
\ expect: error: the file is damaged
\ expect: error: the file is damaged
\ expect: error: the folder is damaged
one-round
\ expect: error: the file is damaged
\ expect: error: the file is damaged
\ expect: error: the folder is damaged
one-round
\ expect: error: the file is damaged
\ expect: error: the file is damaged
\ expect: error: the folder is damaged
one-round
T{ pages-before @ pages-free - 4 < -> true }T

\ Sectors that a disk does not have, and disks that do not exist
here 512 0 drives drive-read
\ expect: error: cannot read from that disk
here 512 0 drive-size 0 drive-read
\ expect: error: cannot read from that disk

\ COPY brings a file to the shared folder, with the same name or another. It overwrites nothing.
copy 3:docs/letters/first.txt
copy "2:A name with more than twenty-six characters.text" short-name
T{ s" first.txt" s" Dear reader" reads? s" short-name" s" a long name" reads? -> true true }T
copy 2:kind.txt first.txt
\ expect: error: that file exists already
delete first.txt
delete short-name

\ A program with the line ends of Windows can be loaded.
load 2:forth.fs
T{ more-from-fat -> 100 }T
new

\ The editor opens files from there, and can save them elsewhere.
look-inside
ed-init           \ see tests/applications/editor.fs
s" 2:forth.fs" doc-open
char \ ed-key
s" fat-copy" doc-rename
doc-store
T{ s" fat-copy" file-exists? doc-changed -> true false }T
delete fat-copy
s" 2:big.bin" doc-open
\ expect: error: that is not a text file
new
