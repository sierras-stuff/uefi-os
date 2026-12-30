\ The other processors, which can be cores of the same chip. Only one runs when the system starts.
\
\ An ACPI table lists all of them. Each waits for two requests from the first one: INIT resets it,
\ and START says in which page of the first MiB its code begins. processors.c has that code, and
\ what they do afterwards: they sleep until there is work for them.
\
\ That work is always a word in machine code. Forth itself is for one processor, as its words share
\ too much. RUN-ON starts the work, and PROCESSOR-RESULTS waits for the end.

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

\ The parts of the memory. The data stack is like that of Forth.
 8 offset: memory-running
24 offset: memory-code                   \ What it runs now. It sets this to 0 at the end.
32 offset: memory-sp
40 offset: memory-error                  \ a text that ends with 0, or 0 if there was no error
48 offset: memory-address                \ that caused the error
56 offset: memory-word                   \ what it has run, until somebody has taken the results
64 offset: memory-top                    \ where the data stack is empty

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
: start-processors ( -- )
  list-processors  processor-total 1 = if exit then
  prepare-processors { page }
  page 0= abort" there is no memory for starting the other processors"
  processor-total 1 ?do i init-request request loop  10 ms
  processor-total 1 ?do i  page 4096 / start-request or  start-processor loop
  finish-processors ;

: processor-count ( -- n ) 0 processor-total 0 ?do i running? if 1+ then loop ;

\ ---- Work

: other-processor ( n -- memory )
  dup 1 processor-total within if dup running? else false then
  0= abort" there is no such processor for this"
  processor processor-memory @ ;
: processor-working? ( n -- flag ) other-processor memory-code @ 0<> ;

256 constant max-arguments
$4031 constant wake-request              \ VECTOR_WAKE in cpu.h
\ Gives it the word, and the upper n items below that.
: run-on ( i*x n xt processor -- )
  alone { n xt number | memory items }
  number other-processor to memory
  memory memory-word @ abort" that processor is busy until processor-results has the results"
  xt word-flags 8 and 0= abort" another processor can only run words in machine code"
  n max-arguments u> abort" that is too much for another processor"
  memory memory-top @ n cells - to items
  sp@ items n cells move  n 0 ?do drop loop
  items memory memory-sp !  0 memory memory-error !  xt memory memory-word !
  xt machine-code memory memory-code !   \ This comes last, as the processor may be awake.
  number wake-request request ;

: zero-length ( text -- length ) 0 begin 2dup + c@ while 1+ repeat nip ;
: report-work { memory | text -- }
  memory memory-error @ to text
  text text zero-length  memory memory-address @ ?dup if
    cr ." address $" base @ swap hex 0 u.r base ! then
  s" on another processor" error-about ;
: take-results ( memory -- i*x )
  alone { memory }
  memory memory-word @ 0= abort" that processor has nothing to do"
  0 memory memory-word !
  memory memory-error @ if memory report-work then
  memory memory-top @ memory memory-sp @ - 8 / 0 max
  0 ?do memory memory-top @ i 1+ cells - @ loop ;
\ Waits until the work is done, and returns what it has left on its stack.
: processor-results ( processor -- i*x )
  other-processor { memory }
  begin memory memory-code @ while wait-turn repeat  memory take-results ;

\ Ends work that takes too long, by starting the processor again.
: stop-processor ( processor -- )
  undisturbed { n }
  n other-processor drop
  n init-request request  10 ms
  n  prepare-processors 4096 / start-request or  start-processor  finish-processors ;

\ ---- Work that several do together. Whoever has nothing else to do helps, and a request from RUN-ON
\ comes before the next one of these. The word is in machine code, and it has to return at once
\ when nothing is left to do, as a processor may come late. It has no data stack.

7 constant max-helpers                   \ Waking more would take longer than what they save.
: idle? { n -- flag } n running? if n processor processor-memory @ memory-code @ 0= else false then ;
: ask-for-help { xt | helpers -- }
  xt machine-code shared-code !  1 shared-requests +!
  processor-total 1 ?do
    helpers max-helpers = if leave then
    i idle? if i wake-request request  1 +to helpers then
  loop ;

\ For FORGET: the word that a processor runs or has run, and its data. All are 0 without one.
: processor-work { n | memory -- address end word }
  n processor processor-memory @ to memory
  memory if memory memory-word @ else 0 then 0= if 0 0 0 exit then
  memory memory-sp @  memory memory-top @  memory memory-word @ ;

: show-state { n | word -- }
  n 0= if ." runs Forth" exit then
  n running? 0= if ." did not start" exit then
  n processor-work to word 2drop
  word 0= if ." has nothing to do" exit then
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
export processor-total processor-work
