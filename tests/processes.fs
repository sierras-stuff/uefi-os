\ Processes: words that run in user mode. They work as usual, but cannot change anything
\ outside of their copy of the system, nor stop it.
new
look-inside

\ They print, count, define words and catch errors as they do elsewhere.
: speak cr ." from inside " 1 2 + . cr ;
safely speak
\ expect: from inside 3 
: define cr s" : word-of-process 7 ; word-of-process 6 * . cr" evaluate ;
safely define
\ expect: 42 
word-of-process
\ expect: error: word-of-process is not defined

\ A process stays until it is ended. It keeps what it has changed, and the kernel does not see it.
variable held-number  5 held-number !
: turn ( a b c -- c b a ) swap rot ;
: add ( n -- sum ) held-number +!  held-number @ ;
process constant one  process constant two
T{ 10 1 1 ' add one in-process  10 1 1 ' add one in-process -> 15 25 }T
T{ 1 1 1 ' add two in-process  held-number @ -> 6 5 }T
100 held-number !
T{ 1 1 1 ' add one in-process -> 26 }T
\ Several numbers in both directions, in the right order
T{ 7 1 2 3 3 3 ' turn one in-process -> 7 3 2 1 }T
T{ 1 2 2 2 ' + one in-process nip -> 3 }T
\ expect: error: the process has no such memory

\ What is not in its copy is out of reach: other memory, ports, and instructions of the
\ processor that are for the kernel.
0 value ours  1 pages to ours  123 ours !
: read-ours ours @ . ;
: write-ours 0 ours ! ;
: use-port 0 $80 port-c! ;
code turn-off cli ret end-code
code stop-all hlt ret end-code
code change-tables mov rax, cr3 ret end-code
safely read-ours
\ expect some error
safely write-ours
\ expect some error
safely use-port
\ expect: error: that is not allowed in user mode
safely turn-off
\ expect: error: that is not allowed in user mode
safely stop-all
\ expect: error: that is not allowed in user mode
safely change-tables
\ expect: error: that is not allowed in user mode
T{ ours @ -> 123 }T
\ The code of the kernel can be read and run, but not changed.
: change-code 0 ['] dup code-of drop c! ;
: change-names 0 ['] dup 24 + @ c! ;
safely change-code
\ expect some error
safely change-names
\ expect some error

\ After an error, a process goes on with its next word. This one is new, so that it knows the
\ words below.
: add ( n -- sum ) held-number +!  held-number @ ;
: empty begin drop again ;
: too-much begin 1 again ;
: divide 1 0 / ;
: caught ['] too-much catch . ." caught" cr ;
0 value one-now
: run-in-one ( xt -- ) 0 0 rot one-now in-process ;
: throws 44 throw ;
code no-stack mov rsp, 0 push rax ret end-code
code use-stack .again: push rax jmp .again end-code
: tell-ours ours 10 type ;
: tell-kernel ['] dup $1000000 + 10 type ;
: tell-too-much here -1 type  here $7fffffffffffffff type ;
: free-other ours 1 free-pages ;
: free-stack sp@ -4096 and 1 free-pages ;
code false-call mov rdi, 12345 db $cd, 48 ret end-code
code strange mov rsp, -1 mov rbp, 1 std db $cd, 48 ret end-code
: again-in-one 0 0 ['] speak one-now in-process ;
0 0 service again-in-one
: endless begin again ;
code endless-code .again: jmp .again end-code
one end-process  process to one-now
' empty run-in-one
\ expect: error: stack underflow
' too-much run-in-one
\ expect: error: stack overflow
' divide run-in-one
\ expect: error: divide error
' caught run-in-one
\ expect: error: stack overflow
\ expect: -1 caught
T{ 0 0 ' throws one-now ' in-process catch nip nip nip nip -> 44 }T
' no-stack run-in-one
\ expect some error
' use-stack run-in-one
\ expect: error: machine stack overflow
T{ 1 1 1 ' add one-now in-process -> 101 }T

\ The kernel looks at every address that a service gets.
' tell-ours run-in-one
\ expect: error: the process has no such memory
' tell-kernel run-in-one
\ expect: error: the process has no such memory
' tell-too-much run-in-one
\ expect: error: there is not enough memory
' free-other run-in-one
\ expect: error: those pages are not allocated
' free-stack run-in-one
\ expect: error: those pages are not allocated
' false-call run-in-one
\ expect: error: a process has called something that is no service

\ Memory of its own, and what it does not give back is freed with it.
: use-pages 3 pages dup 3 4096 * 1 fill  dup 5000 + c@ cr . 3 free-pages 2 pages drop ;
pages-free safely use-pages pages-free - . ." pages lost" cr
\ expect: 1 0 pages lost

\ A process that destroys its whole copy, with what it needs to report an error. The kernel
\ then gives up on it.
: destroy 0 next-wordlist 40 + @  here over -  0 fill ;
: wreck first-task 512 $ff fill  0 @ ;
safely destroy
\ expect some error
safely wreck
\ expect: error: the process cannot go on, not even to report its error
T{ 3 4 + held-number @ -> 7 100 }T

\ Registers and the stack pointer can have any value when an interrupt or a service comes.
' strange run-in-one
\ expect some error
\ expect some error
T{ 1 1 1 ' add one-now in-process -> 102 }T

\ A process can run one of its own words in another one, but not one in itself.
process constant three
' again-in-one 0 0 rot three in-process
\ expect: from inside 3 
' again-in-one 0 0 rot one-now in-process
\ expect: error: the process is running

\ Ctrl-C stops loops in both kinds of code, and the process can be used again.
cr ." loop" cr ' endless run-in-one
\ until: loop
\ wait: 0.3
\ press: ctrl-c
\ until: stopped
cr ." loop 2" cr ' endless-code run-in-one
\ until: loop 2
\ wait: 0.3
\ press: ctrl-c
\ until: stopped
T{ 1 1 1 ' add one-now in-process -> 103 }T

\ A shared loop works there with any number of processors (helpers.fs). It uses only the memory of the process.
variable loops-done
: one-loop ( n -- n ) dup 0= if 1 loops-done +! then 2* ;
: use-loop ( -- sum n ) 100 0 ['] one-loop shared-sum loops-done @ ;
process constant looping
T{ 0 2 ' use-loop looping in-process loops-done @ 0 1 ' processor-count looping in-process processor-count = -> 9900 1 0 true }T
looping end-process

\ Forgetting words does not disturb a process that has a copy of them.
one-now end-process  two end-process  three end-process
