\ The data disk: its files, what happens when it or its catalog is full, damage, and changes that do not get to
\ their end. tools/testing/check-disks.py reads the disk afterwards. attributes.fs tests what else it knows about files.
new
look-inside system-words internals
: reads? ( name length text length -- flag )
  2swap read-file 2dup >r >r text= r> r> free-file ;
\ These words of the server also work in the kernel. So the tests can read the catalog themselves.
: count-taken ( -- blocks ) read-catalog block-map disk-blocks 1 count-char drop-catalog ;
count-taken constant taken-before        \ by files of others
: taken ( -- blocks ) count-taken taken-before - ;

\ Files are written, replaced and deleted as on other disks.
s" Dear reader" s" data:letter" write-file
T{ s" data:letter" s" Dear reader" reads? -> true }T
T{ s" data:letter" find-file? drop nip -> 11 }T
s" Hello" s" data:letter" write-file
T{ s" data:letter" s" Hello" reads? -> true }T
s" " s" data:nothing" write-file
T{ s" data:nothing" s" " reads? s" data:absent" file-exists? -> true false }T
folder data:
\ expect:        5 letter
\ expect:        0 nothing
view data:letter
\ expect: Hello ok
delete data:nothing
T{ s" data:nothing" file-exists? -> false }T
delete data:nothing
\ expect: error: there is no file of that name
s" data:nothing" read-file
\ expect: error: there is no file of that name

\ Capital letters make no difference, and a file keeps the name that it got first.
s" Bye" s" DATA:LETTER" write-file
T{ s" data:Letter" s" Bye" reads? -> true }T
folder data:
\ expect:        3 letter

\ There are no folders. Names can have blanks and up to 255 characters.
s" x" s" data:docs/x" write-file
\ expect: error: a name on the data disk cannot have a slash, a colon or a quote
s" x" s" data:" write-file
\ expect: error: a file needs a name
folder data:docs
\ expect: error: the data disk has no folders
create long-name 300 allot  long-name 300 char n fill  s" data:" long-name swap move
s" longest" long-name 255 write-file
T{ long-name 255 s" longest" reads? -> true }T
long-name 255 delete-file
s" x" s" data:a letter" write-file
T{ s" data:a letter" file-exists? -> true }T
delete "data:a letter"

\ The disk is there for everyone, and always can be changed.
T{ s" data:x" can-change? s" data" data-name? s" 2:data:" data-name? s" dat:x" data-name? -> true true false false }T
allow-writing data:
disks
\ expect:    32768 KiB  data: (can be changed)

\ Only one is used, so there cannot be another. tools/testing/check-usb.py creates some on other computers.
create-data-disk
\ expect: error: there is a data disk already
create-data-disk 1 erase
\ expect: error: there is a data disk already

\ Copies between the kinds of disks, and in a process
: sum-of ( name length -- checksum size ) read-file 2dup checksum -rot dup >r free-file r> ;
copy 3:big.bin data:big
T{ s" data:big" sum-of s" 3:big.bin" sum-of rot = -rot = and -> true }T
copy data:big shared:from-data
T{ s" shared:from-data" sum-of s" 3:big.bin" sum-of rot = -rot = and -> true }T
delete shared:from-data
copy 2:kind.txt data:letter
\ expect: error: that file exists already
: copy-there s" data:letter" s" data:copied" copy-file s" data:copied" s" Bye" reads? ;
process constant user
T{ 0 1 ' copy-there user in-process -> true }T
user end-process

\ A stamp tells whether a file is still the same one, even if it was deleted in the meantime.
s" data:copied" file-stamp constant old-stamp
s" new" s" data:copied" old-stamp write-over
s" newer" s" data:copied" old-stamp write-over
\ expect: error: that file was changed elsewhere
s" newer" s" data:copied" -1 write-over
\ expect: error: that file exists already
s" data:copied" file-stamp constant new-stamp
delete data:copied
s" new" s" data:copied" write-file
T{ s" data:copied" file-stamp new-stamp > -> true }T
delete data:copied

\ The requests are checked as for other disks.
1 file-server share-pages constant lent-pages
: ask-part ( stamp offset bytes address -- n ) 4 s" data:big" files-read ask-files nip nip ;
s" data:big" file-stamp constant big-stamp
big-stamp 0 10 here ask-part
\ expect: error: that memory is not shared
big-stamp 200000 3 lent-pages ask-part
\ expect: error: a part of a file has to begin with a block
big-stamp 196608 3396 lent-pages ask-part
\ expect: error: that is not a part of the file
T{ big-stamp 196608 3395 lent-pages ask-part big-stamp 1+ 0 10 lent-pages ask-part -> 0 1 }T
lent-pages unshare-memory

\ A list of many files needs several messages. The names are found again after the catalog was read anew.
create name-buffer 40 allot
: nth-name ( n -- name length )
  s" data:a file with the number " name-buffer place-text  n>text name-buffer append-text
  name-buffer count ;
: write-many 200 0 do s" some text" i nth-name write-file loop ;
: count-many ( -- n ) 0 200 0 do i nth-name file-exists? if 1+ then loop ;
write-many
variable counted  0 counted !
: count-it ( name length size folder? -- ) 2drop 2drop 1 counted +! ;
s" data:" ' count-it each-file  counted @  0 counted !
s" " ' count-it each-found
constant listed
T{ counted @ listed = counted @ 201 > count-many -> true true 200 }T
file-server stop-server
T{ count-many -> 200 }T

\ The server has read the catalog again.
T{ taken -> 200 50 + }T
: delete-many 200 0 do i nth-name delete-file loop ;
delete-many
T{ taken count-many -> 50 0 }T

\ Every change adds a record to the catalog, until its area is full. Then the other area gets what counts.
: area-now ( -- n ) read-catalog area-number drop-catalog ;
: rewrite ( n -- ) 0 do i n>text long-name 255 write-file loop ;     \ A long name fills it sooner.
: areas-used ( -- flag flag ) false false 10 0 do 200 rewrite area-now if drop true else nip true swap then loop ;
T{ areas-used -> true true }T
T{ long-name 255 s" 199" reads? s" data:letter" s" Bye" reads? taken -> true true 51 }T
long-name 255 delete-file

\ A full disk keeps what it has. A file can be in several pieces.
1048576 constant piece-size
piece-size 6 * file-memory constant piece
: fill-piece piece-size 6 * 0 do i dup 12 rshift xor piece i + c! loop ; fill-piece
: fill-disk ( -- n ) \ and returns how many files there was room for
  40 0 do piece piece-size i nth-name ['] write-file catch if 2drop 2drop i unloop exit then loop 40 ;
fill-disk constant full
\ expect: error: the data disk is full
T{ full 28 33 within full 1- nth-name file-exists? full nth-name file-exists? -> true true false }T
: delete-half full 0 do i nth-name delete-file 2 +loop ;
delete-half
piece piece-size 6 * s" data:pieces" write-file
: piece-sums s" data:pieces" sum-of drop piece piece-size 6 * checksum = ;
T{ piece-sums read-catalog s" pieces" file-named record-of record-places w@ 4 > drop-catalog -> true true }T
: delete-rest full 1 do i nth-name delete-file 2 +loop ;
delete-rest
T{ piece-sums taken -> true 50 1536 + }T
delete data:pieces
piece piece-size 6 * free-file

\ If records that count are damaged, only this disk cannot be used.
s" one" s" data:one" write-file
s" two" s" data:two" write-file
sector-bytes buffer: old-sector  sector-bytes buffer: bad-sector
0 value bad-place
: record-place ( name length -- offset ) file-named record-of area - ;
: change-sector ( address -- ) sector-bytes bad-place data-drive drive-write ;
: damage-one ( -- )
  read-catalog  s" one" record-place  area-number area-sector over sector-bytes / + to bad-place
  old-sector sector-bytes bad-place data-drive drive-read  old-sector bad-sector sector-bytes move
  sector-bytes mod bad-sector + record-file dup c@ 1 xor swap c!  drop-catalog
  bad-sector change-sector ;
damage-one
view data:one
\ expect: error: the catalog of the data disk is damaged
s" x" s" data:three" write-file
\ expect: error: the catalog of the data disk is damaged
T{ s" 2:kind.txt" file-exists? -> true }T
old-sector change-sector
T{ s" data:one" s" one" reads? -> true }T

\ The numbers of a record are checked, even if its checksum is right. REFUSED? changes one, and puts it back.
create old-record max-record allot
: write-record ( record -- ) area - log-end area-number write-area ;
: refused? { xt | record -- flag } \ xt: record --
  read-catalog  s" two" file-named record-of to record
  record old-record record record-length l@ move
  record xt execute  record seal  record write-record
  s" data:one" ['] file-exists? catch if 2drop true else drop false then
  old-record record old-record record-length l@ move  record write-record  drop-catalog ;
T{ ' drop refused? -> false }T
: first-block ( record -- address ) 0 swap place-of ;
: in-catalog 5 swap first-block l! ;
T{ ' in-catalog refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
: past-end disk-blocks swap first-block l! ;
T{ ' past-end refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
: too-many disk-blocks swap first-block 4 + l! ;
T{ ' too-many refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
: twice-used s" one" file-named record-of first-block l@ swap first-block l! ;
T{ ' twice-used refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
: too-large 5000 swap record-size ! ;
T{ ' too-large refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
: no-such-file $ffffff swap record-file l! ;
T{ ' no-such-file refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
: many-pairs 500 swap record-pairs w! ;
T{ ' many-pairs refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
: many-places 1000 swap record-places w! ;
T{ ' many-places refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
: no-name [char] x swap pairs-of 1+ c! ;
T{ ' no-name refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
: same-name >r s" one" r> pairs-of pair-value drop swap move ;
T{ ' same-name refused? -> true }T
\ expect: error: the catalog of the data disk is damaged
T{ s" data:one" s" one" reads? s" data:two" s" two" reads? -> true true }T
delete data:one
delete data:two

\ If the server ends in the middle of a change, the file has its old contents or the new ones, and nothing
\ is lost. That is true as well when the change is the one that needs the other area.
false value full-area?
: tested-reply ( text length code -- text length n )
  full-area? if dup files-write = if open-data area-bytes to log-end then then  file-reply ;
: run-tested ['] tested-reply serve-files ;
file-server stop-server  ' run-tested file-server server-main !
100000 constant cut-size
: write-cut ( char limit -- ) \ and ends the server after so many cycles
  { char limit | shared message }
  0 s" data:" files-find ask-files 2drop drop          \ It has started and read the catalog.
  cut-size file-pages file-server share-pages to shared  shared cut-size char fill
  any-file 0 $21 cut-size shared 5 s" data:cut" files-write file-server post-with to message
  cycles limit + to limit  begin schedule-servers drop  cycles limit > until
  file-server stop-server  message forget-message  shared unshare-memory ;
: same? { text length -- flag } text length text c@ count-char length = ;
: cut-char ( -- char ) \ or -1 if the file is a mixture or has another size
  s" data:cut" read-file 2dup same? over cut-size = and >r over c@ >r free-file r> r> 0= if drop -1 then ;
0 value cut-short  0 value cut-late  0 value cut-wrong
: cut-all
  0 to cut-short  0 to cut-late  0 to cut-wrong
  cut-size file-memory { text | whole-time }
  text cut-size 0 fill  text cut-size s" data:cut" write-file
  cycles text cut-size s" data:cut" write-file cycles swap - to whole-time
  80 1 do
    cut-char  i  whole-time i * 40 / write-cut  cut-char
    dup i = if 2drop 1 +to cut-late else = if 1 +to cut-short else 1 +to cut-wrong then then
  loop  text cut-size free-file ;
cut-all
T{ cut-wrong cut-short 0> cut-late 0> taken -> 0 true true 75 }T
true to full-area?
file-server stop-server
cut-all
T{ cut-wrong cut-short 0> cut-late 0> taken -> 0 true true 75 }T
file-server stop-server  ' run-file-server file-server server-main !
delete data:cut
T{ taken -> 50 }T
s" the end" s" data:last" write-file
