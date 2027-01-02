\ Arithmetic modulo 2^255 - 19, for X25519. A number has 32 bytes in four cells, with the lowest first.
\
\ The results are less than 2^256, but not always less than 2^255 - 19, until REDUCE-NUMBER. As 2^256 is 38 more than twice that prime number,
\ what does not fit into four cells is multiplied by 38 and added at the bottom. No jump depends on the numbers, which are secret.

32 constant number-size
64 buffer: long-product

code multiply-numbers ( a b result -- )
  mov r12, long-product
  xor eax, eax
  mov [r12], rax
  mov [r12 + 8], rax
  mov [r12 + 16], rax
  mov [r12 + 24], rax
  mov rsi, [rbp + 16]
  mov rdi, [rbp + 8]
  mov r13, r12
  xor r8d, r8d
.row:
  mov r9, [rsi + r8*8]
  xor ecx, ecx
  xor r10d, r10d
.cell:
  mov rax, [rdi + r10*8]
  mul r9
  add rax, rcx
  adc rdx, 0
  add [r13 + r10*8], rax
  adc rdx, 0
  mov rcx, rdx
  inc r10d
  cmp r10d, 4
  jb .cell
  mov [r13 + 32], rcx
  add r13, 8
  inc r8d
  cmp r8d, 4
  jb .row
  mov rdi, [rbp]                         ; the upper half, 38 times, and the lower half
  mov r9d, 38
  xor ecx, ecx
  xor r10d, r10d
.fold:
  mov rax, [r12 + r10*8 + 32]
  mul r9
  add rax, rcx
  adc rdx, 0
  add rax, [r12 + r10*8]
  adc rdx, 0
  mov [rdi + r10*8], rax
  mov rcx, rdx
  inc r10d
  cmp r10d, 4
  jb .fold
  imul rcx, r9
  add [rdi], rcx
  adc qword [rdi + 8], 0
  adc qword [rdi + 16], 0
  adc qword [rdi + 24], 0
  sbb rax, rax                           ; all bits are 1 after a carry, and 0 otherwise
  and eax, 38
  add [rdi], rax
  add rbp, 24
  ret
end-code

code add-numbers ( a b result -- )
  mov rsi, [rbp + 16]
  mov rcx, [rbp + 8]
  mov rdi, [rbp]
  mov r8, [rsi]
  mov r9, [rsi + 8]
  mov r10, [rsi + 16]
  mov r11, [rsi + 24]
  add r8, [rcx]
  adc r9, [rcx + 8]
  adc r10, [rcx + 16]
  adc r11, [rcx + 24]
  sbb rax, rax
  and eax, 38
  add r8, rax
  adc r9, 0
  adc r10, 0
  adc r11, 0
  sbb rax, rax
  and eax, 38
  add r8, rax
  mov [rdi], r8
  mov [rdi + 8], r9
  mov [rdi + 16], r10
  mov [rdi + 24], r11
  add rbp, 24
  ret
end-code

code subtract-numbers ( a b result -- ) \ a - b
  mov rsi, [rbp + 16]
  mov rcx, [rbp + 8]
  mov rdi, [rbp]
  mov r8, [rsi]
  mov r9, [rsi + 8]
  mov r10, [rsi + 16]
  mov r11, [rsi + 24]
  sub r8, [rcx]
  sbb r9, [rcx + 8]
  sbb r10, [rcx + 16]
  sbb r11, [rcx + 24]
  sbb rax, rax
  and eax, 38
  sub r8, rax
  sbb r9, 0
  sbb r10, 0
  sbb r11, 0
  sbb rax, rax
  and eax, 38
  sub r8, rax
  mov [rdi], r8
  mov [rdi + 8], r9
  mov [rdi + 16], r10
  mov [rdi + 24], r11
  add rbp, 24
  ret
end-code

code exchange-if ( flag a b -- ) \ Exchanges two pairs of numbers if the flag is 1, and takes the same time if it is 0.
  mov rdi, [rbp]
  mov rsi, [rbp + 8]
  mov rcx, [rbp + 16]
  neg rcx
  xor r8d, r8d
.cell:
  mov rax, [rdi + r8*8]
  mov rdx, [rsi + r8*8]
  mov r9, rax
  xor r9, rdx
  and r9, rcx
  xor rax, r9
  xor rdx, r9
  mov [rdi + r8*8], rax
  mov [rsi + r8*8], rdx
  inc r8d
  cmp r8d, 8
  jb .cell
  add rbp, 24
  ret
end-code

code reduce-number ( number -- ) \ Afterwards, the number is less than 2^255 - 19.
  mov rdi, [rbp]
  mov r8, [rdi]
  mov r9, [rdi + 8]
  mov r10, [rdi + 16]
  mov r11, [rdi + 24]
  mov rcx, $7fffffffffffffff
  mov rax, r11
  shr rax, 63
  and r11, rcx
  imul rax, rax, 19
  add r8, rax
  adc r9, 0
  adc r10, 0
  adc r11, 0
  mov rax, r8                            ; The number is too large if bit 255 is set after adding 19.
  mov rbx, r9
  mov r12, r10
  mov r13, r11
  add rax, 19
  adc rbx, 0
  adc r12, 0
  adc r13, 0
  mov rdx, r13
  sar rdx, 63
  and r13, rcx
  xor rax, r8
  xor rbx, r9
  xor r12, r10
  xor r13, r11
  and rax, rdx
  and rbx, rdx
  and r12, rdx
  and r13, rdx
  xor r8, rax
  xor r9, rbx
  xor r10, r12
  xor r11, r13
  mov [rdi], r8
  mov [rdi + 8], r9
  mov [rdi + 16], r10
  mov [rdi + 24], r11
  add rbp, 8
  ret
end-code

: square-number ( a result -- ) over swap multiply-numbers ;

number-size buffer: inverse-base

\ 1/a is a to the power of 2^255 - 21. All bits of this exponent are 1, except for two.
: invert-number { a result -- }
  a inverse-base number-size move  a result number-size move
  254 0 do
    result result square-number
    i 249 <> i 251 <> and if result inverse-base result multiply-numbers then
  loop ;
