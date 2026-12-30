\ Work for the other processors: words in machine code that run while Forth goes on.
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
: in-forth 1 ;
0 ' in-forth 1 run-on
\ expect: error: another processor can only run words in machine code
0 ' execute 1 run-on
\ expect: error: another processor can only run words in machine code
1000 ' cycles 1 run-on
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
code calls-forth call in-forth ret end-code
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
0 ' calls-forth 1 run-on 1 processor-results
\ expect: error: call of a word that is written in Forth on another processor
0 ' no-return 1 run-on 1 processor-results
\ expect: error: invalid opcode on another processor
T{ 0 ' too-deep 1 run-on 1 ' processor-results catch nip -> -1 }T
\ expect: error: page fault on another processor
T{ 0 ' add-two 1 run-on 1 ' processor-results catch nip -> -1 }T
\ expect: error: page fault on another processor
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
end-code
0 signal !
0 ' count-steps 1 run-on
: many-codes 200 0 do s" code added nop ret end-code" evaluate loop ;
T{ many-codes 1 processor-working? 1 signal ! 1 processor-results 1000 > -> true true }T

\ FORGET keeps what another processor runs, and what its arguments point to.
variable go-on  0 go-on !
wordlist lent
create lent-text 104 c, 105 c,
code lent-code ( text -- char )
.wait:
  cmp qword [go-on], 0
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
T{ 1 processor-working? 1 go-on ! 1 processor-results -> true 105 }T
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
