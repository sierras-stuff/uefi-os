\ What processors and processes have used so far: time, counted in cycles of the processor, and memory. The kernel only
\ collects the numbers. An application makes percentages from two of these lists (applications/system/task-manager).

\ What a process is. The other parts of the system that start processes say so with NAMES-PROCESSES.
0 enum: other-kind server-kind driver-kind helper-kind window-kind job-kind command-kind desktop-kind

structure
  cell: usage-now                        \ when the list was made, in cycles
  cell: usage-rate                       \ how many of them a millisecond has
  cell: usage-free                       \ pages without a use
  cell: usage-ended                      \ the cycles of all processes that have ended
  cell: usage-processors                 \ how many follow, each with its cycles in one cell,
  cell: usage-processes                  \ and how many processes after them
end-structure usage-size

63 constant max-process-name
structure
  cell: spent-number                      \ of the process
  cell: spent-owner                       \ the number of the one that it helps, or 0
  cell: spent-kind
  cell: spent-processor                   \ the last one that had it
  cell: spent-runs                        \ whether it has one now
  cell: spent-cycles
  cell: spent-pages
  max-process-name 1+ bytes: spent-name
end-structure spent-size

\ ---- Names

16 cells buffer: process-namers  0 value process-namer-count
: names-processes ( xt -- ) \ process -- text length kind: the kind is OTHER-KIND for one that the word does not know
  process-namer-count cells process-namers + !  1 +to process-namer-count ;
: process-name { process | kind -- text length kind }
  process process-owner @ if s" " helper-kind exit then
  process-namer-count 0 ?do
    process i cells process-namers + @ execute to kind
    kind other-kind <> if kind unloop exit then  2drop
  loop s" " other-kind ;
: server-name { process | server -- text length kind }
  process process-server @ to server
  server 0= if s" " other-kind exit then
  server server-driver @ ?dup if driver-name count driver-kind else server server-main @ word-name server-kind then ;
' server-name names-processes

\ ---- The list

\ Two cells: what has been counted, and the time since which it goes on, or 0. Another processor can change them in between.
: so-far { now sum | began -- cycles }
  sum cell+ @ to began  sum @  began if now began - 0 max + then ;
kernel' idle_time constant idle-time  kernel' used_before constant used-before
cycles constant first-cycles  uptime constant first-uptime  first-cycles idle-time so-far constant first-idle
: processor-cycles { n now -- cycles } \ with something to do
  n if n running? 0= if 0 exit then  now n processor processor-memory @ memory-busy so-far exit then
  now first-cycles -  now idle-time so-far first-idle - -  0 max ;

: process-count ( -- n ) 0 first-process @ begin dup while swap 1+ swap process-next @ repeat drop ;
: usage-bytes ( -- n ) usage-size  processor-total cells +  process-count spent-size * + ;
: fill-spent { process now entry -- }
  process process-number @ entry spent-number !
  process process-owner @ dup if process-number @ then entry spent-owner !
  process process-processor @ entry spent-processor !  process process-state @ state-running = entry spent-runs !
  now process process-used so-far entry spent-cycles !  process own-pages entry spent-pages !
  process process-name entry spent-kind !  max-process-name min entry spent-name place-text ;
: fill-usage { list | now entry process -- }
  cycles to now  now list usage-now !
  now first-cycles -  uptime first-uptime - 1 max /  1 max list usage-rate !
  pages-free list usage-free !  used-before @ list usage-ended !
  processor-total list usage-processors !  process-count list usage-processes !
  list usage-size + to entry
  processor-total 0 ?do i now processor-cycles entry !  8 +to entry loop
  first-process @ to process
  begin process while process now entry fill-spent  spent-size +to entry  process process-next @ to process repeat ;
: system-usage ( -- address length ) \ until FREE-FILE
  alone usage-bytes { length | list }
  length text-pages pages to list  list 0= abort" there is not enough memory"  list fill-usage  list length ;
: system-usage-for ( -- address length ) usage-bytes service-memory dup fill-usage usage-bytes lend ;
0 2 ' system-usage-for service-by system-usage

export system-usage names-processes process-name other-kind server-kind driver-kind helper-kind window-kind job-kind command-kind desktop-kind
export usage-now usage-rate usage-free usage-ended usage-processors usage-processes usage-size
export spent-number spent-owner spent-kind spent-processor spent-runs spent-cycles spent-pages spent-name spent-size
