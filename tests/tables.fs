\ Tables that grow (common/language/tables.fs), and memory that does.
new
look-inside system-words internals

\ At first, a table has as much room as its definition says, and the rest has no address.
3 24 table: thing
T{ ' thing room-of 0 thing @ 2 thing @ 3 thing -1 thing -> 3 0 0 0 0 }T
3 thing @
\ expect: error: cannot access address $0
\ Each new block has twice as many as the last one. What is there stays at its address.
7 2 thing !  2 thing constant third
T{ 3 ' thing need-entry @ ' thing room-of 2 thing third = third @ 8 thing @ 9 thing -> 0 9 true 7 0 0 }T
T{ 2 ' thing need-entry third = ' thing room-of -> true 9 }T
T{ ' thing another-entry 9 thing = ' thing room-of -> true 21 }T
-1 ' thing need-entry
\ expect: error: a table has no such entry

\ All entries are different, and each knows its number.
: fill-things 1000 0 do i i ['] thing need-entry ! loop ;
: check-things ( -- n ) 0 1000 0 do i thing @ i =  i thing ['] thing entry-number i = and if 1+ then loop ;
T{ fill-things check-things -> 1000 }T
T{ 0 thing 1+ ' thing entry-number here ' thing entry-number 0 ' thing entry-number -> -1 -1 -1 }T

\ A process gets a copy of a table with all blocks, unless it stays in the kernel. What it adds is its own.
: in-user ( i*x in out xt -- j*x ) process >r r@ ['] in-process catch  r> end-process throw ;
T{ 0 1 ' check-things in-user -> 1000 }T
: add-there ( -- n ) 5 5000 ['] thing need-entry !  5000 thing @ ;
T{ ' thing room-of 0 1 ' add-there in-user ' thing room-of rot = 5000 thing -> 5 true 0 }T
4 8 table: secret  stays-in-kernel
9 20 ' secret need-entry !
: read-secret ( -- n ) 20 secret @ ;
T{ read-secret -> 9 }T
0 1 ' read-secret in-user
\ expect some error

\ Memory that grows moves, and its contents go with it. A process begins without any.
memory: notebook
T{ notebook memory-room 10 notebook need-memory 1 over c! c@ notebook memory-room -> 0 1 4096 }T
T{ 5000 notebook need-memory dup c@ swap 4096 + 2 over c! c@ notebook memory-room -> 1 2 8192 }T
T{ 100 notebook need-memory notebook memory-at @ = -> true }T
: read-there ( -- n ) notebook memory-room  10 notebook need-memory drop  notebook memory-room + ;
T{ 0 1 ' read-there in-user notebook memory-room -> 4096 8192 }T

\ FORGET keeps what a table leads to, and frees the blocks of a table that goes.
variable before  4 8 table: kept-words
wordlist scratch
: in-scratch 77 ;
10 16 table: lost
9999 ' lost need-entry drop
T{ 9999 lost 0<> -> true }T
' in-scratch 100 ' kept-words need-entry !
end-wordlist
pages-free before !
forget scratch
T{ pages-free before @ - 39 > 100 kept-words @ execute -> true 77 }T
default-words
