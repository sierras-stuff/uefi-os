\ Work for the other processors: words in machine code and in Forth, which run while the prompt goes on.
\ That they start is tested in drivers.fs.

\ Arguments go to the other processor, and results come back, in the same order.
code add-two ( a b -- a+b ) dpop rax add [rbp], rax ret end-code
code turn ( a b c -- c b a ) mov rax, [rbp] mov rcx, [rbp + 16] mov [rbp], rcx mov [rbp + 16], rax ret end-code
T{ 3 4 2 ' add-two 1 run-on 1 processor-results -> 7 }T
T{ 9 1 2 3 3 ' turn 1 run-on 1 processor-results -> 9 3 2 1 }T
\ Words of the system that are in machine code work, too, also with no arguments or no results.
T{ s" abc" 2 ' checksum 1 run-on 1 processor-results s" abc" checksum = -> true }T
T{ 0 ' cycles 1 run-on 1 processor-results 0= -> false }T
T{ 5 1 ' drop 1 run-on 1 processor-results -> }T

\ Both run at the same time: the other one waits for a number that Forth writes later.
variable signal  variable answered
code answer-signal
.wait:
  cmp qword [signal], 0
  je .wait
  mov qword [answered], 1
  ret
end-code
0 signal ! 0 answered !
T{ 0 ' answer-signal 1 run-on 20 ms 1 processor-working? answered @ -> true 0 }T
processors
\ expect: 1: runs answer-signal (APIC 1)
T{ 1 signal ! 1 processor-results answered @ 1 processor-working? -> 1 false }T

\ While it is busy, or its results have not been taken, it gets nothing else.
T{ 6 1 ' negate 1 run-on 10 ms 1 processor-working? -> false }T
processors
\ expect: 1: has finished negate (APIC 1)
0 ' cycles 1 run-on
\ expect: error: that processor is busy until processor-results has the results
T{ 1 processor-results -> -6 }T
1 processor-results
\ expect: error: that processor has nothing to do

\ What cannot be run, and where
0 ' emit 1 run-on
\ expect: error: emit only works on the first processor
0 ' exit 1 run-on
\ expect: error: that word only works in a definition
2000 ' cycles 1 run-on
\ expect: error: that is too much for another processor
0 ' cycles 0 run-on
\ expect: error: there is no such processor for this
0 ' cycles 5000 run-on
\ expect: error: there is no such processor for this
T{ 0 ' cycles -1 ' run-on catch nip nip nip -> -1 }T
\ expect: error: there is no such processor for this

\ An error there is reported by PROCESSOR-RESULTS, and the processor goes on with the next work.
code bad-address mov rax, [$10] ret end-code
code bad-division xor ecx, ecx mov eax, 1 cqo idiv rcx ret end-code
code no-return nop end-code
code too-deep
.again:
  push rax
  jmp .again
end-code
0 ' bad-address 1 run-on
1 processor-results
\ expect: address $10
\ expect: error: page fault on another processor
0 ' bad-division 1 run-on 1 processor-results
\ expect: error: divide error on another processor
0 ' no-return 1 run-on 1 processor-results
\ expect: error: invalid opcode on another processor
T{ 0 ' too-deep 1 run-on 1 ' processor-results catch nip -> -1 }T
\ expect: error: kernel stack overflow on another processor
T{ 0 ' add-two 1 run-on 1 ' processor-results catch nip -> -1 }T
\ expect: error: stack underflow on another processor
T{ 3 4 2 ' add-two 1 run-on 1 processor-results -> 7 }T

\ Work that does not end can be stopped. Ctrl-C ends only the waiting.
code endless
.again:
  jmp .again
end-code
0 ' endless 1 run-on
cr ." waiting" cr
\ until: waiting
1 processor-results
\ wait: 0.3
\ press: ctrl-c
\ until: stopped
T{ 1 processor-working? 1 stop-processor 1 processor-working? -> true false }T
T{ 3 4 2 ' add-two 1 run-on 1 processor-results -> 7 }T

\ Machine code can be added meanwhile, although the memory for it is not executable for a moment.
\ The work counts until it is told to stop, and calls another word again and again.
\ Writing to cr3 makes the processor look up each time what is executable.
code step inc rax ret end-code
code count-steps ( -- n )
  xor eax, eax
.next:
  mov rdx, cr3
  mov cr3, rdx
  call step
  cmp qword [signal], 0
  je .next
  dpush rax
  ret
end-code any-processor
0 signal !
0 ' count-steps 1 run-on
: many-codes 200 0 do s" code added nop ret end-code" evaluate loop ;
T{ many-codes 1 processor-working? 1 signal ! 1 processor-results 1000 > -> true true }T

\ FORGET keeps what another processor runs, and what its arguments point to.
variable may-end  0 may-end !
wordlist lent
create lent-text 104 c, 105 c,
code lent-code ( text -- char )
.wait:
  cmp qword [may-end], 0
  je .wait
  dpop rdx
  movzx eax, byte [rdx + 1]
  dpush rax
  ret
end-code
lent-text 1 ' lent-code 1 run-on
end-wordlist
forget lent
overwrite
wordlist filler code fill-code ud2 end-code end-wordlist
T{ 1 processor-working? 1 may-end ! 1 processor-results -> true 105 }T
forget filler

\ Every processor can work at the same time.
code spin ( n -- n ) mov rcx, [rbp]
.next:
  dec rcx
  jnz .next
  ret
end-code
: start-all processor-count 1 ?do i 1000 * 1 ['] spin i run-on loop ;
: sum-all 0 processor-count 1 ?do i processor-results + loop ;
T{ start-all sum-all processor-count dup 1- * 2/ 1000 * = -> true }T

\ Many short pieces of work, one after the other, to see that no request is lost
: short-work { | sum -- sum } 5000 0 do i 1 2 ['] add-two 1 run-on 1 processor-results +to sum loop sum ;
T{ short-work -> 12502500 }T

\ ---- Words in Forth

\ Loops, named values, texts, words made with DOES>, and words that call others
: square dup * ;
: sum-squares { n | sum -- sum } n 0 ?do i square +to sum loop sum ;
: vowels ( text length -- n ) 0 -rot bounds ?do i c@ case [char] a of 1+ endof [char] o of 1+ endof endcase loop ;
: count-down ( n -- n ) begin dup while dup 7 = if exit then 1- repeat ;
: letter ( n -- char ) s" abcdef" drop + c@ ;
: times create , does> @ * ;  5 times five-times
: factorial ( n -- n! ) dup 2 < if drop 1 else dup 1- recurse * then ;
: compare-both ( n xt -- flag ) { n xt } n 1 xt 1 run-on 1 processor-results n xt execute = ;
T{ 1000 ' sum-squares compare-both 20 ' count-down compare-both 3 ' letter compare-both -> true true true }T
T{ 9 ' five-times compare-both 12 ' factorial compare-both 3 1 ' count-down 1 run-on 1 processor-results -> true true 0 }T
T{ s" good morning, all" 2 ' vowels 1 run-on 1 processor-results -> 4 }T

\ Forth and machine code can call each other there. The return stack has to survive that.
code square-more ( n -- n ) call square  inc qword [rbp]  xor r12, r12  call sum-squares  xor r12, r12 ret end-code
: both-kinds ( n -- n ) { n } 3 0 do n i + square-more loop + + n + ;
T{ 5 ' both-kinds compare-both -> true }T
\ EXECUTE gets a word that nobody could check before.
T{ 5 ' negate 2 ' execute 1 run-on 1 processor-results -> -5 }T
: do-it ( i*x xt -- j*x ) execute 1+ ;
T{ 5 ' square 2 ' do-it 1 run-on 1 processor-results -> 26 }T
T{ 5 ' alone 2 ' do-it 1 run-on 1 ' processor-results catch nip -> -1 }T
\ expect: error: alone only works on the first processor

\ RUN-ON looks for words that do not work there, however deep they are, and also after a jump and an EXIT.
: far1 dup if exit then begin while repeat 0 0 ?do loop cr ;
: far2 s" far" 2drop far1 ;  : far3 { a } a far2 a five-times ;
0 1 ' far3 1 run-on
\ expect: error: emit only works on the first processor
: with-task alone 1 ;  0 ' with-task 1 run-on
\ expect: error: alone only works on the first processor
0 ' tasks 1 run-on
\ expect: error: alone only works on the first processor
\ Work there has a stack and a number base of its own, so words that only use these run, also when it starts again.
: as-hex ( n -- char char ) hex n>text drop dup c@ swap 1+ c@ base @ 16 = ;
T{ 0 ' depth 1 run-on 1 processor-results  1 2 2 ' depth 1 run-on 1 processor-results -> 0 1 2 2 }T
T{ 255 1 ' as-hex 1 run-on 1 processor-results base @ -> 102 102 true 10 }T
\ Each piece of work starts in decimal, whatever the one before has set.
T{ 1 s" 77" 2 ' text>n 1 run-on 1 processor-results -> 1 77 true }T
0 ' forth 1 run-on
\ expect: error: forth only works on the first processor
: only-here 1 ; first-only  : uses-it only-here ;  0 ' uses-it 1 run-on
\ expect: error: only-here only works on the first processor
create some-data  0 ' some-data 1 run-on
\ A refused word leaves the processor free.
T{ 1 processor-results some-data = 3 4 2 ' + 1 run-on 1 processor-results -> true 7 }T
\ Words that call each other in a circle are looked at once.
variable later  : count-this ( n -- ) dup 0> if 1- later @ execute then ;  : count-that count-this ;  ' count-that later !
T{ 9 1 ' count-this 1 run-on 1 processor-results -> 0 }T

\ Errors that words cause themselves, and those of the stacks
: divide ( a b -- a/b ) dup 0= abort" zero was given" / ;
T{ 8 2 2 ' divide 1 run-on 1 processor-results -> 4 }T
8 0 2 ' divide 1 run-on 1 processor-results
\ expect: error: zero was given on another processor
: throws throw 6 ;
T{ 0 1 ' throws 1 run-on 1 processor-results  5 1 ' throws 1 run-on 1 ' processor-results catch nip -> 6 5 }T
T{ 0 ' abort 1 run-on 1 ' processor-results catch nip -> -1 }T
: too-deep-in-forth recurse ;  0 ' too-deep-in-forth 1 run-on 1 processor-results
\ expect: error: return stack overflow on another processor
: too-much begin 1 again ;  0 ' too-much 1 run-on 1 processor-results
\ expect: error: stack overflow on another processor
: takes-too-much r> r> r> drop ;  0 ' takes-too-much 1 run-on 1 processor-results
\ expect: error: return stack underflow on another processor
: takes-from-nothing drop ;  0 ' takes-from-nothing 1 run-on 1 processor-results
\ expect: error: stack underflow on another processor

\ A definition that does not end can be stopped, and FORGET keeps what one uses, also what it got as an
\ item and has taken from the stack.
: forever begin again ;
T{ 0 ' forever 1 run-on 5 ms 1 processor-working? 1 stop-processor 1 processor-working? -> true false }T
: starts-it ( xt -- n ) execute 1+ ;
0 may-end !
wordlist lent-forth
: told-by-now begin may-end @ until ;
: hidden-part told-by-now 33 ;
' hidden-part 1 ' starts-it 1 run-on
end-wordlist
forget lent-forth
overwrite
wordlist filler : fill1 1 2 3 ; code fill-code ud2 end-code end-wordlist
T{ 1 processor-working? 1 may-end ! 1 processor-results -> true 34 }T
forget filler
\ The same for machine code, which leaves its address nowhere else
0 may-end !
wordlist lent-machine
code machine-wait .wait: cmp qword [may-end], 0 je .wait mov eax, 44 dpush rax ret end-code
' machine-wait 1 ' starts-it 1 run-on
end-wordlist
forget lent-machine
overwrite
wordlist filler code fill-code ud2 end-code end-wordlist
T{ 1 processor-working? 1 may-end ! 1 processor-results -> true 45 }T
forget filler

\ Definitions that are added meanwhile do not disturb those that run.
: counts-until ( -- n ) 0 begin 1+ 3 square-more drop signal @ until ;
0 signal !
0 ' counts-until 1 run-on
: many-words 200 0 do s" : added-word 1 + dup drop ; code added nop ret end-code" evaluate loop ;
T{ many-words 1 processor-working? 1 signal ! 1 processor-results 100 > -> true true }T

\ All at the same time, each with its own stacks
: start-sums processor-count 1 ?do i 100 * 1 ['] sum-squares i run-on loop ;
: sums-right? ( -- flag ) true processor-count 1 ?do i processor-results i 100 * sum-squares = and loop ;
: many-sums 200 0 do start-sums sums-right? 0= if ." wrong" cr then loop ;
T{ many-sums -> }T

\ ---- Loops that all processors run together

\ Every number comes once, whatever the first one is and however many there are.
1000 constant many  create hits many allot
: hit ( n -- ) hits + dup c@ 1+ swap c! ;
: hit-once? { stop start -- flag }
  hits many erase  stop start ['] hit shared-loop
  true many 0 do hits i + c@  i start stop within 1 and = and loop ;
T{ many 0 hit-once? 7 3 hit-once? 4 3 hit-once? 3 3 hit-once? -> true true true true }T
T{ hits many erase 3 7 ' hit shared-loop hits many 0 count-char -> many }T
: all-sizes ( -- flag ) true 300 0 do i 5 + 5 hit-once? and loop ;
T{ all-sizes -> true }T
T{ 1000000 0 ' square shared-sum -> 333332833333500000 }T
: same ( n -- n ) ;
T{ 5 -5 ' same shared-sum 0 0 ' same shared-sum depth -> -5 0 2 }T
\ Machine code works, and so does a word that takes a very different time for each number.
code triple ( n -- n ) mov rax, [rbp] lea rax, [rax + rax * 2] mov [rbp], rax ret end-code
: uneven ( n -- n ) dup 100 mod 0= if 100000 0 do loop then ;
T{ 1000 0 ' triple shared-sum 1000 0 ' uneven shared-sum -> 1498500 499500 }T
\ All of them take part. Each notes the memory that its stack is in.
create stacks-seen 64 cells allot  variable who-next
: who ( n -- ) sp@ 16384 / swap cells stacks-seen + !  200000 0 do loop ;
: different ( n -- n ) \ how many of the first n are not in the list again after them
  { n } 0 n 0 do true n i 1+ ?do stacks-seen i cells + @ stacks-seen j cells + @ <> and loop if 1+ then loop ;
\ On a busy host, a processor of QEMU can come too late for one loop, so there are several attempts.
: all-take-part? ( -- flag )
  10 0 do 64 0 ['] who shared-loop  64 different processor-count >= if true unloop exit then loop false ;
T{ all-take-part? -> true }T

\ One that has other work, or results that nobody has taken, is left out and keeps them.
T{ 6 1 ' negate 1 run-on 1000 0 ' same shared-sum 1 processor-results -> 499500 -6 }T
\ Errors come back, whoever has them, and all processors are free again.
driver-words internals
: all-free? ( -- flag ) true processor-count 1 ?do i processor processor-memory @ memory-word @ 0= and loop ;
: fails-late ( n -- ) 900 = abort" nine hundred" ;
T{ 1000 0 ' fails-late ' shared-loop catch nip nip nip 0<> all-free? -> true true }T
\ expect some error
: throws-late ( n -- ) 10 = if 77 throw then ;
T{ 1000 0 ' throws-late ' shared-loop catch nip nip nip all-free? -> 77 true }T
1000 0 ' same shared-loop
\ expect some error
1000 0 ' drop shared-sum
\ expect some error
1000 0 ' . shared-loop
\ expect: error: type only works on the first processor
: nested ( n -- ) 0 ['] drop shared-loop ;  10 0 ' nested shared-loop
\ expect: error: catch only works on the first processor
T{ all-free? 1000 0 ' same shared-sum -> true 499500 }T
\ Ctrl-C ends the word everywhere, even if it never ends itself.
: forever-there ( n -- ) drop begin again ;
cr ." all wait" cr
\ until: all wait
100 0 ' forever-there shared-loop
\ wait: 0.3
\ press: ctrl-c
\ until: stopped
T{ all-free? 1000 0 ' same shared-sum -> true 499500 }T
\ Two tasks at once: the second loop runs only on the first processor.
variable other-sum  0 other-sum !
: other-task 200 0 do 1000 0 ['] same shared-sum other-sum +! loop ;
' other-task start-task drop
: many-shared ( -- flag ) true 200 0 do 1000 0 ['] same shared-sum 499500 = and loop ;
T{ many-shared -> true }T
: await-other 1000 0 do other-sum @ 99900000 = if leave then 1 ms loop ;
T{ await-other other-sum @ -> 99900000 }T

\ Processes only use a processor that has nothing else to do, and give it back when RUN-ON needs it.
system-words internals
: endless begin again ;
process constant runner  0 0 ' endless runner start-in-process
T{ schedule runner process-processor @ free-processor? -> false }T
: all-take-turns ( -- flag )
  true processor-count 1 ?do schedule i 1 ['] sum-squares i run-on i processor-results i sum-squares = and loop ;
T{ all-take-turns -> true }T
T{ schedule runner process-state @ 0<> runner process-finished @ -> true 0 }T
runner end-process
T{ 1 free-processor? -> true }T
