\ Words in machine code that only the files after the assembler need. The registers are explained
\ in words.asm: rbp points to the last item, and all but rbx, r12 and r15 can be changed.

\ ---- Arithmetic

code */mod ( a b c -- remainder a*b/c ) \ with a 128-bit product
  dpop rcx
  dpop rax
  imul qword [rbp]
  idiv rcx
  mov [rbp], rdx
  dpush rax
  ret
end-code
: */ ( a b c -- a*b/c ) */mod nip ;

\ ---- Texts and data

code count-char ( text length char -- n )
  dpop rax
  dpop rcx
  mov rdx, [rbp]
  xor r8d, r8d
  test rcx, rcx
  jle .done
.next:
  cmp [rdx], al
  jne .other
  inc r8
.other:
  inc rdx
  dec rcx
  jnz .next
.done:
  mov [rbp], r8
  ret
end-code

code checksum ( text length -- n ) \ the FNV-1a hash
  dpop rcx
  mov rdx, [rbp]
  mov eax, 2166136261
  test rcx, rcx
  jle .done
.next:
  movzx r8d, byte [rdx]
  xor eax, r8d
  imul eax, eax, 16777619
  inc rdx
  dec rcx
  jnz .next
.done:
  mov [rbp], rax
  ret
end-code

\ For FORGET. Looks at every address for a cell that has a number from LOW up to HIGH. Without
\ one, it returns the end twice.
code next-pointer ( address end low high -- address end )
  dpop rcx
  dpop rdx
  mov rsi, [rbp]
  mov rdi, [rbp + 8]
  sub rcx, rdx
  lea r8, [rsi - 8]
.next:
  cmp rdi, r8
  ja .none
  mov rax, [rdi]
  sub rax, rdx
  cmp rax, rcx
  jb .done
  inc rdi
  jmp .next
.none:
  mov rdi, rsi
.done:
  mov [rbp + 8], rdi
  ret
end-code

\ ---- Networks send the highest byte of a number first.

code net-w@ ( address -- n )
  mov rcx, [rbp]
  movzx eax, word [rcx]
  rol ax, 8
  mov [rbp], rax
  ret
end-code
code net-w! ( n address -- )
  dpop rcx
  dpop rax
  rol ax, 8
  mov [rcx], ax
  ret
end-code
code net-l@ ( address -- n )
  mov rcx, [rbp]
  mov eax, [rcx]
  bswap eax
  mov [rbp], rax
  ret
end-code
code net-l! ( n address -- )
  dpop rcx
  dpop rax
  bswap eax
  mov [rcx], eax
  ret
end-code

\ ---- Hardware

\ Registers of devices that are not in memory but at ports, for 8 and 16 bits
code port-c@ ( port -- n )
  mov rdx, [rbp]
  xor eax, eax
  in al, dx
  mov [rbp], rax
  ret
end-code
code port-c! ( n port -- )
  dpop rdx
  dpop rax
  out dx, al
  ret
end-code
code port-w@ ( port -- n )
  mov rdx, [rbp]
  xor eax, eax
  in ax, dx
  mov [rbp], rax
  ret
end-code
code port-w! ( n port -- )
  dpop rdx
  dpop rax
  out dx, ax
  ret
end-code

\ Counts so fast that nobody can tell what the lowest digits will be.
code cycles ( -- n )
  rdtsc
  shl rdx, 32
  or rax, rdx
  dpush rax
  ret
end-code

public */mod */ count-char checksum next-pointer net-w@ net-w! net-l@ net-l!
public port-c@ port-c! port-w@ port-w! cycles
