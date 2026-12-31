\ The other processors, which can be cores of the same chip. Only one runs when the system starts.
\
\ An ACPI table lists all of them. Each waits for two requests from the first one: INIT resets it,
\ and START says in which page of the first MiB its code begins. processors.c has that code, and
\ what they do afterwards: they sleep until there is work for them.
\
\ That work is a word, in Forth or in machine code. RUN-ON starts it, and PROCESSOR-RESULTS waits
\ for the end. Tasks, the dictionary, output and devices have no locks, so only the first processor
\ can use them. The words for these have the flag of FIRST-ONLY, and RUN-ON refuses every word that
\ needs one of them.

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
0 value processor-total                  \ how many there are. Number 0 is the one that runs this.

\ The parts of the memory. The two stacks are like those of Forth.
  0 offset: memory-kernel-top
  8 offset: memory-running
 16 offset: memory-tables                \ see struct cpu_tables in cpu.c
 24 offset: memory-work                  \ The word that it runs. It sets this to 0 at the end.
 32 offset: memory-sp
 40 offset: memory-error                 \ the address of a text, or 0 if there was no error
 48 offset: memory-address               \ that caused the error, or the word that did
 56 offset: memory-word                  \ what it has run, until somebody has taken the results
 64 offset: memory-top                   \ where the data stack is empty
 72 offset: memory-return-top
 88 offset: memory-error-length
 96 offset: memory-thrown
16384 constant stack-bytes               \ of each stack

\ A process has no processors, but it can have helpers, which run words at the same time and use its memory.
\ For them, all that follows from RUN-ON on works in a process as it is: the table there has the memory of the
\ helpers, and only the short words that follow are services (kernel/system/helpers.fs). A process begins with an
\ empty table.
: need-helpers ( -- ) ;                  \ fills the table of a process
: use-table ( -- ) processor-total 0= if need-helpers then ;

: known? ( id -- flag ) false processor-total 0 ?do over i processor processor-id @ = or loop nip ;
: add-processor ( id -- )
  dup known?  processor-total max-processors = or if drop exit then
  processor-total processor processor-id !  1 +to processor-total ;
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
  n processor processor-memory @ ?dup 0= if new-processor then
  dup n processor processor-memory !  dup starting-processor !
  dup 0= if drop exit then  reset-processor
  n page request  n 2 wait-running
  n running? 0= if n page request  n 100 wait-running then    \ Some need the request twice.
  n running? 0= if n init-request request then ;

$4031 constant wake-request              \ VECTOR_WAKE in cpu.h
: interrupt-processor ( n -- ) wake-request request ;
\ Waits until it does not run a process. An interrupt can come just before the work begins, and be lost.
: vacate { n memory -- }
  begin memory memory-word @ 0=  memory memory-work @ 0<> and while n interrupt-processor repeat ;

\ They may have started before. A process would never continue if its processor were reset.
: start-processors ( -- )
  alone list-processors  processor-total 1 = if exit then
  processor-total 1 ?do i running? if i  i processor processor-memory @  vacate then loop
  prepare-processors { page }
  page 0= abort" there is no memory for starting the other processors"
  processor-total 1 ?do i init-request request loop  10 ms
  processor-total 1 ?do i  page 4096 / start-request or  start-processor loop
  finish-processors ;

: processor-count ( -- n ) use-table  0 processor-total 0 ?do i running? if 1+ then loop ;

\ ---- Which words can run there

\ A definition can if all that it uses can. Each definition that has been found is on this list
\ once, and what it uses is looked at when it is its turn.
2000 constant max-found
max-found cells buffer: found-words
0 value found-count
: found? { xt -- flag }
  found-count 0 ?do i cells found-words + @ xt = if true unloop exit then loop false ;
: check-word { xt -- }
  xt word-flags first-flag and if
    xt word-name s" only works on the first processor" error-about then
  xt word-kind dup kind-forth = swap kind-does = or 0= if exit then
  xt found? if exit then
  found-count max-found = abort" that word uses too many others"
  xt found-words found-count cells + !  1 +to found-count ;

: jump? ( xt -- flag ) \ whether the cell after it is an address in the definition
  case
    ['] branch of true endof     ['] 0branch of true endof   ['] (?do) of true endof
    ['] (loop) of true endof     ['] (+loop) of true endof   false swap
  endcase ;
\ Goes up to the EXIT that no jump leads past.
: check-items { item | last -- }
  begin
    item @ check-word
    item @ jump? if item cell+ @ last max to last then
    item @ ['] exit = item @ ['] (exit-locals) = or  item last < 0= and 0=
  while item item-size +to item repeat ;
: check-support ( xt -- ) \ causes an error if another processor cannot run the word
  dup word-flags 2 and abort" that word only works in a definition"
  0 to found-count  check-word
  0 begin dup found-count < while
    dup cells found-words + @
    dup word-kind kind-does = if >does @ else >body then check-items  1+
  repeat drop ;

\ ---- Work

: wake-processor ( n -- ) wake-request request ;           \ because there is work
: wait-for-work ( n time -- ) 2drop wait-turn ;           \ until it is done or the time has come, or less long
: other-processor ( n -- memory )
  use-table  dup 1 processor-total within if dup running? else false then
  0= abort" there is no such processor for this"
  processor processor-memory @ ;
: processor-working? ( n -- flag )
  other-processor dup memory-word @ 0<> swap memory-work @ 0<> and ;

256 constant max-arguments
\ The system uses a processor for processes while it has nothing else to do (kernel/system/schedule.fs).
\ Such work ends soon after an interrupt, and nobody wants results from it.
: free-processor? { n | memory -- flag }
  n running? 0= if false exit then
  n processor processor-memory @ to memory
  memory memory-word @  memory memory-work @ or 0= ;
: processor-tables ( n -- tables ) processor processor-memory @ memory-tables @ ;
: start-slice { item xt n | memory -- } \ runs a word with one item there
  n processor processor-memory @ to memory
  item memory memory-top @ 1 cells - !  memory memory-top @ 1 cells - memory memory-sp !
  0 memory memory-error !  xt memory memory-work !  n interrupt-processor ;

\ Gives it the word, and the upper n items below that.
: run-on ( i*x n xt processor -- )
  alone { n xt number | memory items }
  number other-processor to memory
  memory memory-word @ abort" that processor is busy until processor-results has the results"
  number memory vacate
  xt check-support
  n max-arguments u> abort" that is too much for another processor"
  memory memory-top @ n cells - to items
  sp@ items n cells move  n 0 ?do drop loop
  items memory memory-sp !  xt memory memory-word !
  0 memory memory-error !  0 memory memory-thrown !
  xt memory memory-work !                \ This comes last, as the processor may be awake.
  number wake-processor ;

\ Reports it here. For a word that it cannot run, there is no text.
: report-work { memory -- }
  memory memory-thrown @ throw
  memory memory-error-length @ 0= if
    memory memory-address @ word-name s" only works on the first processor" error-about then
  memory memory-address @ ?dup if cr ." address $" base @ swap hex 0 u.r base ! then
  memory memory-error @ memory memory-error-length @ s" on another processor" error-about ;
: take-results ( memory -- i*x )
  alone { memory }
  memory memory-word @ 0= abort" that processor has nothing to do"
  0 memory memory-word !
  memory memory-error @ if memory report-work then
  memory memory-top @ memory memory-sp @ - 8 / 0 max
  0 ?do memory memory-top @ i 1+ cells - @ loop ;
\ Waits until the work is done, and returns what it has left on its stack.
: processor-results ( processor -- i*x )
  dup other-processor { n memory }
  begin memory memory-word @ 0<>  memory memory-work @ 0<> and while n uptime 1000 + wait-for-work repeat
  memory take-results ;

\ Ends work that takes too long, by starting the processor again.
: stop-processor ( processor -- )
  undisturbed { n }
  n dup other-processor vacate
  n init-request request  10 ms
  n  prepare-processors 4096 / start-request or  start-processor  finish-processors ;

\ ---- Work that several do together. Whoever has nothing else to do helps, and a request from
\ RUN-ON comes before the next one of these. The word has to return at once when nothing is left to
\ do, as a processor may come late. It has no stacks for Forth, so it has to be in machine code.

7 constant max-helpers                   \ Waking more would take longer than what they save.
: idle? { n -- flag }
  n running? if n processor processor-memory @ memory-work @ 0= else false then ;
: ask-for-help { xt | helpers -- }
  xt shared-word !  1 shared-requests +!
  processor-total 1 ?do
    helpers max-helpers = if leave then
    i idle? if i wake-request request  1 +to helpers then
  loop ;

\ For FORGET: one of the three stacks of a processor that is working. Nothing says where they end
\ now, so this is all of their memory.
: processor-stack { n stack | memory -- address end }
  n processor processor-memory @ to memory
  stack case
    0 of memory memory-kernel-top endof  1 of memory memory-top endof
    2 of memory memory-return-top endof  0 swap
  endcase @ dup stack-bytes - swap ;
\ The word that a processor runs or has run, and its data. All are 0 without one.
: processor-work { n | memory -- address end word }
  n processor processor-memory @ to memory
  memory if memory memory-word @ else 0 then 0= if 0 0 0 exit then
  memory memory-sp @  memory memory-top @  memory memory-word @ ;

: show-state { n | word -- }
  n 0= if ." runs Forth" exit then
  n running? 0= if ." did not start" exit then
  n processor-work to word 2drop
  word 0= if
    n free-processor? if ." has nothing to do" else ." runs a process" then exit
  then
  n processor-working? if ." runs " else ." has finished " then  word word-name type ;
: processors ( -- )
  processor-total 0 ?do
    cr i 0 .r ." : "
    i show-state
    ."  (APIC " i processor processor-id @ 0 .r ." )"
  loop cr ;

' start-processors catch drop
.( processors: ) processor-count . cr

export processors processor-count run-on processor-results processor-working? stop-processor
export processor-total processor-work processor-stack
export free-processor? interrupt-processor processor-tables start-slice
