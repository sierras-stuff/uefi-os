\ The assembler: from text to machine code.
\ How code and Forth work together is tested in machine-code.fs.

\ On one line, and over several with labels in both directions and comments
code asm-square ( n -- n*n ) dpop rax  imul rax, rax  dpush rax  ret end-code
T{ 12 asm-square -> 144 }T
code asm-gcd ( a b -- gcd )
  dpop rcx              ; a comment
  dpop rax              \ another
.next:
  test rcx, rcx
  jz .done              ; forward
  xor edx, edx
  div rcx
  mov rax, rcx
  mov rcx, rdx
  jmp .next
.done: dpush rax
  ret
end-code
T{ 48 36 asm-gcd 17 5 asm-gcd -> 12 1 }T
: use-gcd 1000 0 do 48 36 asm-gcd drop loop 270 192 asm-gcd ;
T{ use-gcd -> 6 }T

\ Variables, constants, other code, data in the code, and names with a dash.
variable asm-count  5 constant five-5  8 value cell-8
code asm-bump add qword [asm-count], five-5-1  inc qword [asm-count] ret end-code
T{ 10 asm-count ! asm-bump asm-bump asm-count @ -> 20 }T
code asm-twice call asm-bump  mov rax, asm-count  add qword [rax], cell-8 * 10  jmp asm-bump end-code
T{ asm-count @ asm-twice asm-count @ swap - -> 90 }T

\ A value is read when the code is assembled. Later changes have no effect on the code.
T{ 9 to cell-8 asm-twice asm-count @ -> 200 }T

\ A part of a structure stands for its offset.
structure cell: asm-first l: asm-second end-structure asm-parts
create asm-data 5 , 7 ,
T{ code asm-part ( address -- n ) mov rcx, [rbp] mov eax, [rcx + asm-second] mov [rbp], rax ret end-code asm-data asm-part -> 7 }T

\ Data in the code, found through its label
code asm-prime ( n -- prime ) mov rax, [rbp]  lea rdx, [.primes]  movzx eax, byte [rdx+rax]
  mov [rbp], rax  ret
.primes: db 2, 3, 5, 7
  dw $1234
end-code
T{ 0 asm-prime 3 asm-prime 4 asm-prime -> 2 7 $34 }T
code asm-table mov eax, [.data + 4]  dpush rax ret .data: dd 1, 0xabc end-code
T{ asm-table -> $abc }T

code asm-breaks int 48 int 200 ret end-code
T{ ' asm-breaks code-of drop dup l@ swap 4 + c@ -> $c8cd30cd $c3 }T

\ Text that is evaluated can have code in it.
T{ s" code asm-seven mov eax, 7 dpush rax ret end-code asm-seven" evaluate -> 7 }T

\ The code is where CODE-OF says, and has the right length.
T{ ' asm-square code-of nip ' asm-square code-of drop c@ -> 21 $48 }T

\ Names of instructions mean the same as before in Forth.
T{ 12 10 and 0 or -> 8 }T
T{ 1 2 asm-square + -> 5 }T

\ Mistakes in the text. None of them leaves a definition open.
code asm-bad mov rax, ebx
\ expect: error: the operands have different sizes
code asm-bad mov ax, bl
\ expect: error: the operands have different sizes
code asm-bad inc [rax]
\ expect: error: say byte, word, dword or qword to give the size
code asm-bad jmp .nowhere end-code
\ expect: error: .nowhere is not defined
code asm-bad .a: .a:
\ expect: error: .a is already defined
code asm-bad frob rax
\ expect: error: frob is not an instruction
code asm-bad again: ret
\ expect: error: again: is not a label; labels start with a dot
code asm-bad mov rax, space
\ expect: error: space cannot be used as an operand
code asm-bad mov rax,
\ expect: error: an operand is missing
code asm-bad add al, 256
\ expect: error: the number is too big
code asm-bad mov rax, [rbx + rcx*3]
\ expect: error: a register can only be multiplied by 1, 2, 4 or 8
code asm-bad mov rax, .x
\ expect: error: get the address of a label with lea, as in lea rax, [.name]
code asm-bad mov [rax], [rbx]
\ expect: error: say byte, word, dword or qword to give the size
code asm-bad mov qword [rax], [rbx]
\ expect: error: this instruction does not take these operands
code asm-bad ret rax
\ expect: error: rax is not an instruction
asm-bad
\ expect: error: asm-bad is not defined
