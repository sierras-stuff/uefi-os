\ Machine code that calls Forth, is called by it, and causes errors.
code asm-square ( n -- n*n ) dpop rax  imul rax, rax  dpush rax  ret end-code
: thrower 5 throw ;

\ The built-in words are written the same way, so that code can call them.
code asm-calls ( a b -- b*b+a ) call dup call *  call +  call dup  call . ret end-code
T{ 2 5 asm-calls -> 27 }T
T{ ' dup code-of 0> swap 0> -> true true }T

\ Every register except the stack pointers may be changed.
code asm-trash mov rbx, -1 mov r12, rbx mov rcx, rbx mov r13, rbx mov r14, rbx mov r15, rbx mov rdi, rbx std ret end-code
T{ 1 asm-trash 2 -> 1 2 }T
: asm-in-loop 3 0 do i asm-trash loop ;
T{ asm-in-loop -> 0 1 2 }T

\ Words in Forth too, with CALL, JMP and conditional jumps.
: cube dup dup * * ;
: cell-array create cells allot does> swap cells + ;
5 cell-array asm-cells
code asm-cube mov rbx, 7 mov r12, rbx std push rbx call cube pop rcx sub rcx, rbx add [rbp], rcx jmp cube end-code
T{ 2 asm-cube -> 512 }T
code asm-if ( n flag -- ) dpop rax test rax, rax jnz cube call cube call negate ret end-code
T{ 3 1 asm-if 3 0 asm-if -> 27 -27 }T
: asm-use 3 0 do i asm-cube loop ;
T{ asm-use -> 0 1 512 }T

\ In both directions, several levels deep, with loops and the return stack in use.
code asm-down ( n -- ) call execute ret end-code
variable deeper
: level ( n -- sum ) dup if dup 1- deeper @ asm-down 1 0 do + loop then ;
' level deeper !
T{ 100 level -> 5050 }T

\ Words made with DOES>, words in C, and errors that pass through the code.
code asm-does mov eax, 3 dpush rax call asm-cells mov rcx, rbp dpop rax mov qword [rax], 77 ret end-code
T{ asm-does 3 asm-cells @ -> 77 }T
code asm-evaluate call evaluate ret end-code
T{ s" 1 2 +" asm-evaluate s" asm-cube" asm-evaluate -> 19683 }T
code asm-throw push 1 push 2 push 3 call thrower ret end-code
T{ 1 ' asm-throw catch 2 -> 1 5 2 }T
: asm-catches ['] asm-throw catch 10 + ;
code asm-around call asm-catches call asm-catches ret end-code
: asm-loop 2 0 do asm-around i loop ;
T{ asm-loop -> 15 15 0 15 15 1 }T

\ Code without RET runs into the bytes behind it, which are not an instruction.
code asm-no-return call cube end-code
T{ 2 ' asm-no-return catch nip -> -1 }T
\ expect: error: invalid opcode

\ Wrong code must not damage the words that exist.
: finish-at-zero 0 5 finish-code ;
' finish-at-zero start-code asm-bad
\ expect: error: cannot access address $0
T{ 5 asm-square -> 25 }T
: finish-negative here -1 finish-code ;
' finish-negative start-code asm-bad
\ expect: error: there is no room for more machine code
T{ 6 asm-square -> 36 }T

\ Operands that are words, but cannot be used like that
code asm-bad call cube+1
\ expect: error: nothing can be added to a word
code asm-bad call if
\ expect: error: if cannot be used as an operand
code asm-bad jmp [cube]
\ expect: error: cube cannot be used as an operand
code asm-bad call exit
\ expect: error: exit cannot be used as an operand
' space code-of
\ expect: error: that word is not written in assembly

\ Mistakes while it runs are reported like those of Forth words. The last one tries to
\ change itself.
code asm-null xor eax, eax mov rax, [rax] ret end-code
T{ ' asm-null catch -> -1 }T
\ expect: error: cannot access address $0
asm-square
\ expect: error: stack underflow
code asm-divide xor ecx, ecx div rcx ret end-code asm-divide
\ expect: error: divide error
code asm-endless nop end-code asm-endless
\ expect: error: invalid opcode
code asm-deep call .again .again: call .again end-code asm-deep
\ expect: error: kernel stack overflow
code asm-modify lea rax, [.x] mov byte [rax], 0 .x: ret end-code
T{ ' asm-modify catch -> -1 }T
\ expect some error: it contains the address
T{ 7 asm-square -> 49 }T

\ Interrupts must not need room on the kernel stack. This waits for some with
\ the stack pointer close to the end of it.
code asm-edge ( room -- ) dpop rdx  mov rbx, rsp  mov rax, rbx  and rax, -4096
  lea rsp, [rax + rdx - 0xf000]
  mov ecx, 100000000
.wait: dec ecx  jnz .wait
  mov rsp, rbx  ret end-code
T{ 16 asm-edge 192 asm-edge 5 -> 5 }T
