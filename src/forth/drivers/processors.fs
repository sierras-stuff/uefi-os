\ The other processors, which can be cores of the same chip. Only one runs when the system starts.
\
\ An ACPI table lists all of them. Each waits for two requests from the first one: INIT resets it,
\ and START says in which page of the first MiB its code begins. processors.c has that code, and
\ what they do afterwards: they halt. Forth is for one processor so far.

\ In the table of ENTRIES, which has two types for processors. The numbers of the second type
\ can be above 255.
0 constant processor-entry
3 offset: entry-id         4 offset: entry-enabled
9 constant big-processor-entry
4 offset: big-entry-id     8 offset: big-entry-enabled

1024 constant max-processors
structure
  cell: processor-id                     \ its number for the interrupt controllers
  cell: processor-memory                 \ struct processor in processors.c, or 0
end-structure processor-size
max-processors processor-size table: processor
0 value listed                           \ how many there are. Number 0 is the one that runs this.
8 offset: memory-running

: known? ( id -- flag ) false listed 0 ?do over i processor processor-id @ = or loop nip ;
: add-processor ( id -- )
  dup known?  listed max-processors = or if drop exit then
  listed processor processor-id !  1 +to listed ;
: add-entry ( entry -- )
  dup entry-type c@ case
    processor-entry of
      dup entry-enabled l@ 1 and if dup entry-id c@ add-processor then endof
    big-processor-entry of
      dup big-entry-enabled l@ 1 and if dup big-entry-id l@ add-processor then endof
  endcase drop ;
: list-processors ( -- )
  this-cpu add-processor  entries ?do i add-entry i +entry +loop ;

: running? ( n -- flag )
  dup 0= if drop true exit then
  processor processor-memory @ dup if memory-running c@ 0<> then ;
: wait-running { n limit -- } \ for as many milliseconds
  uptime limit + to limit
  begin n running? 0=  uptime limit < and while repeat ;

$4500 constant init-request
$4600 constant start-request             \ and the number of the page
: request ( n request -- ) swap processor processor-id @ swap send-request drop ;

\ They all use STARTING-PROCESSOR, so the next one has to wait until this one is done with it. If it
\ does not start, another INIT makes sure that it cannot do so later.
: start-processor { n page -- }
  new-processor dup n processor processor-memory !  dup starting-processor !
  0= if exit then
  n page request  n 2 wait-running
  n running? 0= if n page request  n 100 wait-running then    \ Some need the request twice.
  n running? 0= if n init-request request then ;
: start-processors ( -- )
  list-processors  listed 1 = if exit then
  prepare-processors { page }
  page 0= abort" there is no memory for starting the other processors"
  listed 1 ?do i init-request request loop  10 ms
  listed 1 ?do i  page 4096 / start-request or  start-processor loop
  finish-processors ;

: processor-count ( -- n ) 0 listed 0 ?do i running? if 1+ then loop ;
: processors ( -- )
  listed 0 ?do
    cr i 0 .r ." : "
    i 0= if ." runs Forth" else i running? if ." halted" else ." did not start" then then
    ."  (APIC " i processor processor-id @ 0 .r ." )"
  loop cr ;

' start-processors catch drop
.( processors: ) processor-count . cr

export processors processor-count
