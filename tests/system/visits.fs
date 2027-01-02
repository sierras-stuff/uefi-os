\ Tasks that visit other processors (src/kernel/forth/task.c). A task goes there when its turn ends in a word of these
\ tests, and comes back for each word that needs the first processor. With only one processor, all of this has to work, too.
new
default-words system-words internals driver-words internals

: several? processor-count 1 > ;
: soon ( xt -- flag ) \ whether the word returns true within two seconds
  uptime 2000 + { xt end } begin xt execute if true exit then uptime end < while 1 ms repeat false ;

\ A task that only calculates goes, and stays while nobody needs it. The first processor is free then.
variable counted  0 counted !
: counts begin 1 counted +! again ;
' counts start-task constant counter
: gone? counter task-away @ 0<> ;
T{ ' gone? soon -> several? }T
: goes-on? counted @ 5 ms counted @ <> ;
T{ goes-on? -> true }T
: has-visitor? false processor-total 1 ?do i processor processor-memory @ memory-visitor @ counter = or loop ;
T{ ' has-visitor? soon -> several? }T
\ STOP-TASK ends it there.
T{ counter stop-task counter task-exists? counted @ 5 ms counted @ = -> false true }T

\ A word that needs the first processor runs there, and the task goes on in the middle of its definition, with its
\ loops, named values and both stacks.
variable result  variable trips
: spend ( ms -- ) uptime + begin 200 0 do loop uptime over > until drop ;
: work ( n -- n ) 20000 0 do 1+ loop ;
: travels { | sum before -- } \ counts how often it was elsewhere at the end of the work
  0 to sum
  100 0 do i work +to sum  this-task task-away @ drop  depth to before  3 4 i 1+ 0 do loop 2drop  depth before - +to sum loop
  sum result ! ;
T{ 0 result ! ' travels start-task finish result @ -> 2004950 }T

\ Machine code about the processor itself, such as its interrupts, stays on the first one without being told.
code naps hlt ret end-code
code flags-off cli nop sti ret end-code
code page-tables mov rax, cr3 ret end-code
code only-adds add rax, rcx ret end-code
code anywhere rdmsr ret end-code any-processor
: for-first? ( xt -- flag ) word-flags 128 and 0<> ;
T{ ' naps for-first? ' flags-off for-first? ' page-tables for-first? ' only-adds for-first? ' anywhere for-first?
-> true true true false false }T
: many-naps 30 0 do i work drop naps loop 7 result ! ;
T{ 0 result ! ' many-naps start-task finish result @ -> 7 }T

\ CATCH and THROW, also over several levels, and with machine code in between
: fails-at ( n -- ) work 5 throw ;
code through-code ( n -- ) call fails-at ret end-code
: catches { | sum -- } 50 0 do i ['] fails-at catch nip +to sum  i ['] through-code catch nip +to sum loop sum result ! ;
T{ 0 result ! ' catches start-task finish result @ -> 500 }T
\ Machine code calls a definition that leaves and one that comes back. Its own registers and its stack go along.
: long-sum ( n -- sum ) 0 swap 0 do i + loop ;
: home-word ( n -- n ) uptime drop 1+ ;
code mixed ( n -- n ) push rbx  call long-sum  xor r12, r12  call home-word  call work  pop rbx ret end-code
: uses-mixed { | sum -- } 30 0 do 50000 mixed +to sum loop sum result ! ;
T{ 0 result ! ' uses-mixed start-task finish result @ 50000 long-sum 20001 + 30 * = -> true }T
\ So does EXECUTE, and a word made with DOES>.
: times create , does> @ work swap work * 20000 - ;  3 times three-times
: executes { | sum -- } 20 0 do 4 ['] three-times execute +to sum loop sum result ! ;
T{ 0 result ! ' executes start-task finish result @ 4 three-times 20 * = -> true }T

\ CATCH, numbers as text, and the variables of the task do not need the first processor. If the task had to come back for
\ them, it would be there again and again, and its processor would note a later time.
variable rounds  variable wrong-rounds
: same-number? ( n -- flag ) dup n>text text>n if = else drop false then ;
: in-hex? ( -- flag ) hex 255 n>text s" ff" text= decimal ;
: right-round? ( -- flag ) 1234 ['] same-number? catch 0= and  in-hex? and  base @ 10 = and  this-task task-stack-base @ depth 0 > and 0<> and ;
: stays-away ( -- ) 0 rounds !  0 wrong-rounds !  begin right-round? 0= if 1 wrong-rounds +! then  1 rounds +! again ;
: since-of { t | found -- n }
  processor-total 1 ?do i processor processor-memory @ dup memory-visitor @ t = if memory-since @ to found else drop then loop found ;
: stays? { | t since -- flag }
  ['] stays-away start-task to t
  several? 0= if 20 ms t stop-task true exit then
  50 ms  t since-of to since  50 ms  t since-of since = since 0<> and  t stop-task ;
T{ stays? rounds @ 100 > wrong-rounds @ -> true true 0 }T
\ Levels of CATCH that begin and end on different processors, with named values and the return stack in use
variable levels-xt
: levels { n | a -- n }
  n work to a  7 >r
  n if n 1- levels-xt @ catch ?dup if nip n + 1- throw then drop then
  r> 7 <> abort" the return stack is wrong"  a 20000 - n <> abort" a named value is wrong"
  n 0= if 5 home-word 5 - throw then n ;
' levels levels-xt !
: uses-levels { | sum -- } 10 0 do 5 ['] levels catch nip +to sum loop sum result ! ;
T{ 0 result ! ' uses-levels start-task finish result @ -> 110 }T

\ Errors there are like those of any task: they are reported, and only end this task. CATCH gets them as well.
: bad-read 30 spend 200 0 do i work drop loop $10 @ ;
T{ ' bad-read start-task finish -> }T
\ expect: error: cannot access address $10
\ expect: the task has ended
code bad-code mov eax, 1 xor ecx, ecx cqo idiv rcx ret end-code
: divides 200 0 do i work drop loop bad-code ;
: caught-there ['] divides catch result ! ;
T{ 0 result ! ' caught-there start-task finish result @ -> -1 }T
\ expect: error: divide error
: too-deep 2000 0 do loop recurse ;
: catches-deep ['] too-deep catch result ! ;
T{ 0 result ! ' catches-deep start-task finish result @ -> -1 }T
\ expect: error: return stack overflow
: too-full begin 1 200 0 do loop again ;
: catches-full ['] too-full catch result ! ;
T{ 0 result ! ' catches-full start-task finish result @ -> -1 }T
\ expect: error: stack overflow
code deep-code .again: push rax jmp .again end-code
: too-deep-code 200 0 do i work drop loop deep-code ;
: catches-code ['] too-deep-code catch result ! ;
T{ 0 result ! ' catches-code start-task finish result @ -> -1 }T
\ expect: error: kernel stack overflow

\ More tasks than processors: each gets its turns, and +! loses nothing if several use it at once.
variable total  0 total !
: adds 300000 0 do 1 total +! loop ;
: many-add { n | -- } n 0 do ['] adds start-task loop n 0 do finish loop ;
T{ 0 total ! 10 many-add total @ -> 3000000 }T
\ Words with ALONE never run at the same time.
variable apples  variable pears  variable wrong  0 wrong !
: swap-one alone apples @ 1- apples ! 20 0 do loop pears @ 1+ pears ! ;
: looks alone apples @ pears @ + 0<> if 1 wrong +! then ;
: swaps 3000 0 do swap-one looks loop ;
: many-swap { n | -- } n 0 do ['] swaps start-task loop n 0 do finish loop ;
T{ 0 apples ! 0 pears ! 6 many-swap apples @ pears @ wrong @ -> -18000 18000 0 }T

\ The word at the prompt can leave, too, and Ctrl-C gets it back, also from machine code that does not end.
code endless .again: jmp .again end-code
: endless-words begin 1 counted +! again ;
: looks-away first-task task-away @ 0<> result ! ;
: observes 20 ms looks-away ;
: works-long ( -- ) 30 0 do 30 0 do i work drop loop loop ;
T{ 0 result ! ' observes start-task works-long finish result @ -> several? }T
cr ." no end" cr
\ until: no end
endless-words
\ wait: 0.2
\ press: ctrl-c
\ until: stopped
: leaves-first 200 0 do i work drop loop endless ;
cr ." machine code" cr
\ until: machine code
leaves-first
\ wait: 0.4
\ press: ctrl-c
\ until: stopped

\ If every task is away, the first processor sleeps, and goes on when one comes back.
T{ 0 works-long uptime drop -> 0 }T

\ A processor is needed for something else: RUN-ON and shared loops get it at once.
: many-count ( -- tasks ) processor-count 0 do ['] counts start-task loop ;
: stop-all ( tasks -- ) processor-count 0 do stop-task loop ;
: square dup * ;
: others-work? ( -- flag )
  several? 0= if true exit then
  true 100 0 do 7 1 ['] square 1 run-on 1 processor-results 49 = and 2 ms loop ;
: still-works? ( -- flag ) many-count 20 ms others-work? result ! stop-all result @ ;
T{ still-works? 1000 0 ' square shared-sum -> true 332833500 }T
\ So do processes: this one ends, although there are as many tasks as processors.
: process-work ( -- n ) 0 200 0 do i work drop 1+ loop ;
process constant worker
: process-goes-on? ( -- n ) many-count 20 ms  0 1 ['] process-work worker in-process result ! stop-all result @ ;
T{ process-goes-on? -> 200 }T
worker end-process
\ A task in machine code can be stopped there. Without another processor, it would keep the only one.
: stays-there several? 200 0 do i work drop loop if endless then begin again ;
' stays-there start-task constant stubborn
T{ 400 ms stubborn stop-task stubborn task-exists? -> false }T

\ FORGET waits until all tasks are here, as it has to look at their stacks.
wordlist visited
: adds-one 1+ ;
: uses-it 3000 0 do 0 300 0 do adds-one loop drop loop 9 result ! ;
end-wordlist
T{ 0 result ! visited ' uses-it forth start-task 20 ms forget visited overwrite finish result @ -> 9 }T
