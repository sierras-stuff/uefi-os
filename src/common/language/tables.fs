\ Tables: many of one size, all 0 at first.
\
\   16 note-size table: nth-note
\
\ has room for 16 notes. NTH-NOTE takes a number and gives the address of that note. A table has no greatest size.
\ NEED-ENTRY and ANOTHER-ENTRY make it larger, with a block of pages that has twice as many as the last one. What is there
\ already stays where it is, so addresses can be kept.
\
\ The kernel copies the blocks of its tables to each process, as it does with the dictionary. STAYS-IN-KERNEL after the
\ definition prevents that, for large tables that no process uses. FORGET searches the blocks, and frees those of a table
\ that it removes.

24 constant blocks-per-table                  \ Each is twice as large, so the memory of a computer ends long before that.
structure                                \ the body of the word
  cell: table-size                       \ of one entry. run_table in words/interpreter.asm knows these places, too.
  cell: table-first                      \ how many are in the table itself
  cell: table-room                       \ the same, with those in blocks
  cell: table-private                    \ whether processes get no copy of the blocks
  blocks-per-table cells bytes: table-blocks
end-structure table-header
structure                                \ struct table_block in internal.h
  cell: block-link
  cell: block-pages
  cell: block-table                      \ the word
  cell: block-private
end-structure block-header
kernel' table_blocks constant all-blocks

: table: ( n size "name" -- )
  swap 1 max swap  2dup (table:)
  over ,  0 ,  here blocks-per-table cells dup allot erase
  *  here over allot align  swap erase ;

: stays-in-kernel ( -- ) true newest >body table-private ! ;
: room-of ( table -- n ) >body table-room @ ;    \ how many entries it has memory for
: grow-table { table | body place count pages-needed block -- }
  table >body to body
  body table-blocks to place
  begin place @ while place cell+ to place repeat
  place body table-header + = abort" this table cannot grow any more"
  body table-room @ body table-first @ + to count
  count body table-size @ * block-header + 4095 + 4096 / to pages-needed
  pages-needed pages to block  block 0= abort" there is not enough memory"
  block pages-needed 4096 * erase
  pages-needed block block-pages !  table block block-table !  body table-private @ block block-private !
  all-blocks @ block block-link !  block all-blocks !
  block place !  count body table-room +! ;
\ The address of this entry, for which there may not have been room before
: need-entry ( n table -- address )
  alone { n table }
  n 0< abort" a table has no such entry"
  begin n table room-of < 0= while table grow-table repeat  n table execute ;
\ One that has never been used, for a table whose entries are all taken
: another-entry ( table -- address ) alone dup room-of swap need-entry ;

\ Memory that grows, but moves when it does. NEED-MEMORY makes room for so many bytes and returns the address, and what was
\ there is there again. A process cannot reach the pages of the kernel, so there it begins without any.
structure
  cell: memory-at
  cell: memory-pages
  cell: memory-mode                      \ that of USER-MODE, when the pages were taken
end-structure memory-size
kernel' user_mode constant user-mode
: memory: ( "name" -- ) create here memory-size dup allot erase ;
: memory-room ( memory -- bytes ) dup memory-mode @ user-mode c@ = if memory-pages @ 4096 * else drop 0 then ;
: need-memory ( bytes memory -- address )
  alone { bytes memory | room wanted new }
  memory memory-room to room
  bytes room > if
    bytes room 2* max 4095 + 4096 / to wanted
    wanted pages to new  new 0= abort" there is not enough memory"
    room if memory memory-at @ new room move  memory memory-at @ memory memory-pages @ free-pages then
    new memory memory-at !  wanted memory memory-pages !  user-mode c@ memory memory-mode !
  then memory memory-at @ ;

\ The number of the entry at this address, or -1 if there is none
: entry-number { address table | n count at place -- n | -1 }
  table >body table-first @ to count
  table >body table-header + to at  table >body table-blocks to place
  begin
    address at -  count table >body table-size @ * u< if
      address at - table >body table-size @ /mod n +  swap if drop -1 then exit
    then
    place @ 0=  place table >body table-header + = or if -1 exit then
    count +to n  count 2* to count
    place @ block-header + to at  place cell+ to place
  again ;
