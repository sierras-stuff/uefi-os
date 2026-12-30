\ Words in machine code that only the files after the assembler need. The registers are explained
\ in words.asm: rbp points to the last item, and all but rbx, r12 and r15 can be changed.
\
\ RUN-DIRECTLY, at the end, makes them the same as the words that the kernel has from the start.
\ They run without RUN_USER, which saves the registers of the interpreter. That is faster, and
\ those that say INNER work with these registers. Other machine code cannot call them, because
\ it may have changed the registers.

: inner ( -- ) newest >flags dup l@ code-flag xor swap l! ;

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

\ ---- The other two stacks, without what these words add

code rp@ ( -- address )
  dpush r12
  ret
end-code inner compile-only
code kernel-sp ( -- address )
  lea rax, [rsp + 8]
  dpush rax
  ret
end-code

\ The index of the loop around this one. The return stack has the index and limit of both.
code j ( -- n )
  mov rax, [r12 + 16]
  dpush rax
  ret
end-code inner compile-only

\ ---- DOES>

\ What the words do that it makes: like a definition, but with the address of their data
code (run-does)
  lea r12, [r12 - 8]
  mov [r12], rbx
  mov rbx, [rdi + 16]                    ; what follows DOES>
  add rdi, 40
  dpush rdi
  ret
end-code inner
' (run-does) machine-code constant run-does
run-does kinds 4 cells + !

\ Ends the definition that contains it, and lets the newest word do the rest of that.
kernel' task constant task-variable
code (does>)
  mov rax, [task-variable]
  mov rax, [rax + 72]                    ; its wordlist
  mov rax, [rax]                         ; the newest word there
  mov rcx, run-does
  mov [rax + 8], rcx
  mov [rax + 16], rbx
  mov rbx, [r12]
  lea r12, [r12 + 8]
  ret
end-code inner compile-only first-only

\ Forgets named values. r15 points above them, to the r15 of the caller.
code (drop-locals)
  mov r12, r15
  mov r15, [r12]
  lea r12, [r12 + 8]
  ret
end-code inner compile-only

\ What follows can have names of its own.
: does> ( -- )
  (locals-names) @ if postpone (drop-locals) then  0 (locals-names) !
  postpone (does>) ; immediate compile-only

\ ---- Processes

\ In a process, the words that the kernel has to carry out have this as their code. The
\ address of the word is in rdi, and the kernel finds the numbers for it with rbp.
code (in-kernel)
  int 48                                 ; VECTOR_CALL in cpu.h
  ret
end-code inner
' (in-kernel) machine-code constant runs-in-kernel

\ ---- Hardware

\ Registers of devices that are at ports instead of in memory, for 8 and 16 bits
code port-c@ ( port -- n )
  mov rdx, [rbp]
  xor eax, eax
  in al, dx
  mov [rbp], rax
  ret
end-code first-only
code port-c! ( n port -- )
  dpop rdx
  dpop rax
  out dx, al
  ret
end-code first-only
code port-w@ ( port -- n )
  mov rdx, [rbp]
  xor eax, eax
  in ax, dx
  mov [rbp], rax
  ret
end-code first-only
code port-w! ( n port -- )
  dpop rdx
  dpop rax
  out dx, ax
  ret
end-code first-only

\ Counts so fast that its lowest digits cannot be predicted.
code cycles ( -- n )
  rdtsc
  shl rdx, 32
  or rax, rdx
  dpush rax
  ret
end-code

\ This leaves out (RUN-DOES), which is only code. With its own code as its kind, it would look like
\ a word made by DOES>.
: run-directly ( -- )
  newest begin dup while
    dup word-kind 1 = over ['] (run-does) <> and if dup machine-code over >code ! then @
  repeat drop ;
run-directly
export rp@ kernel-sp (does>) (drop-locals) runs-in-kernel
forth-list move-words j does> */mod */
export count-char checksum next-pointer net-w@ net-w! net-l@ net-l!
export port-c@ port-c! port-w@ port-w! cycles
