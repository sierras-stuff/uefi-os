\ The Task Manager: what runs, and what it uses. This file makes a table from the list of the kernel
\ (kernel/system/usage.fs). The command PROCESSES uses the same table. The shares are for the time between two of these lists.

default-words system-words internals file-words internals driver-words internals ui-words internals gui-words internals
part task-manager-words

\ ---- The last two lists of the kernel, or 0

0 value usage  0 value usage-length
0 value usage-past  0 value past-length
: take-usage ( -- )
  usage-past if usage-past past-length free-file then
  usage to usage-past  usage-length to past-length  system-usage to usage-length to usage ;
: nth-busy ( n list -- cycles ) usage-size + swap cells + @ ;
: nth-spent { n list -- entry } list usage-size +  list usage-processors @ cells +  n spent-size * + ;
: used-by-number { number list -- entry | 0 }
  list usage-processes @ 0 ?do i list nth-spent spent-number @ number = if i list nth-spent unloop exit then loop 0 ;

\ In thousandths of the time of one processor
: interval ( -- cycles ) usage-past if usage usage-now @ usage-past usage-now @ - 1 max else 0 then ;
: share-of { now past -- n } interval if now past - 0 max 1000 * interval / 1000 min else 0 then ;
: processor-share { n -- share } n usage nth-busy  usage-past if n usage-past nth-busy else 0 then  share-of ;

\ ---- The table. The first row is the kernel: all work of the processors that was for no process.

structure
  cell: row-number                       \ of the process, or 0 for the kernel
  cell: row-kind
  cell: row-processor                    \ or -1
  cell: row-cycles
  cell: row-share
  cell: row-pages                        \ or -1
  256 bytes: row-name
end-structure row-bytes
32 row-bytes table: nth-row
0 value row-count

: kernel-cycles { list | sum -- cycles }
  list usage-processors @ 0 ?do i list nth-busy +to sum loop
  list usage-processes @ 0 ?do i list nth-spent spent-cycles @ negate +to sum loop
  sum list usage-ended @ - 0 max ;
\ With several processors, this can be more than the time of one.
: kernel-share ( -- share )
  interval if usage kernel-cycles usage-past kernel-cycles - 0 max 1000 * interval / else 0 then ;
: first-row { | row -- }
  0 ['] nth-row need-entry to row
  0 row row-number !  other-kind row row-kind !  -1 row row-processor !
  usage kernel-cycles row row-cycles !  kernel-share row row-share !  -1 row row-pages !
  s" kernel" row row-name place-text ;
: name-row { entry row | owner -- }
  entry spent-kind @ helper-kind = if
    entry spent-owner @ usage used-by-number to owner
    s" helps " row row-name place-text  owner if owner spent-name count row row-name append-text then exit
  then
  s" " row row-name place-text  entry spent-kind @ driver-kind = if s" driver " row row-name append-text then
  entry spent-name count dup 0= if 2drop s" process" then row row-name append-text ;
: fill-row { entry row | past -- }
  entry spent-number @ row row-number !  entry spent-kind @ row row-kind !
  entry spent-processor @ row row-processor !  entry spent-pages @ row row-pages !
  entry spent-cycles @ row row-cycles !
  usage-past if entry spent-number @ usage-past used-by-number to past then
  entry spent-cycles @  past if past spent-cycles @ else 0 then  share-of row row-share !
  entry row name-row ;
: fill-rows ( -- )
  first-row  usage usage-processes @ 1+ to row-count
  row-count 1 ?do i 1- usage nth-spent  i ['] nth-row need-entry  fill-row loop ;

\ ---- The order of the rows

0 enum: by-name by-processor by-share by-time by-memory
by-share value row-order
memory: sorted-rows                      \ their addresses
: nth-sorted ( n -- row ) cells sorted-rows memory-at @ + @ ;
: order-value ( row -- n )
  row-order case
    by-processor of row-processor @ negate endof
    by-share of row-share @ endof
    by-time of row-cycles @ endof
    by-memory of row-pages @ endof
    drop drop 0 0
  endcase ;
: comes-before? { row other | value other-value -- flag } \ the largest first, and names from a to z
  row-order by-name = if row row-name count other row-name count name-before? exit then
  row order-value to value  other order-value to other-value
  value other-value = if row row-number @ other row-number @ < else value other-value > then ;
: sort-rows { | place row -- }
  row-count cells sorted-rows need-memory to place
  row-count 0 ?do
    i nth-row to row  i cells place +
    begin dup place > if row over 8 - @ comes-before? else false then while
      dup 8 - @ over !  8 -
    repeat row swap !
  loop ;
: update-rows ( -- ) take-usage fill-rows sort-rows ;

\ ---- As text

create row-text 256 allot
: add-text ( text length -- ) row-text append-text ;
: add-blanks ( n -- ) begin dup 0> while bl row-text append-char 1- repeat drop ;
: add-left { text length width -- } \ cut off, with at least one blank after it
  text length width 1- min add-text  width length - 1 max add-blanks ;
: add-right { text length width -- } width length - add-blanks  text length add-text ;

create part-text 32 allot
: with-tenth ( n -- text length ) \ 123 is 12.3
  10 /mod n>text part-text place-text  [char] . part-text append-char  [char] 0 + part-text append-char  part-text count ;
: share-text ( share -- text length ) with-tenth part-text place-text  [char] % part-text append-char  part-text count ;
: time-text { cycles | ms -- text length }
  cycles usage usage-rate @ / to ms
  ms 1000 < if ms n>text part-text place-text  s"  ms" else ms 100 / with-tenth part-text place-text  s"  s" then
  part-text append-text  part-text count ;
: memory-text ( pages -- text length )
  dup 0< if drop s" " exit then  40 * 1024 / with-tenth 2drop  s"  MiB" part-text append-text  part-text count ;
: processor-text ( n -- text length ) dup 0< if drop s" " else n>text then ;
