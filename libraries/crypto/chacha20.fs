\ ChaCha20 (RFC 8439) encrypts data: a key of 32 bytes and a number of 12 bytes, the nonce, give an endless row of bytes that look
\ random. The data are combined with them by xor, and doing the same again decrypts them. No two messages may have the same key and nonce.
\
\   key nonce first-block start-cipher  address length mix-with-cipher     -- changes the bytes at ADDRESS

structure
  16 bytes: cipher-words                 \ always the same text
  32 bytes: cipher-key
  4 bytes: cipher-counter                \ the number of the block
  12 bytes: cipher-nonce
  64 bytes: cipher-block                 \ 64 of the bytes that look random
end-structure cipher-size
cipher-size buffer: cipher

\ A round changes four numbers at a time: the columns of a square of 16 numbers, and then its diagonals.
create quarter-rounds
0 c, 4 c,  8 c, 12 c,   1 c, 5 c,  9 c, 13 c,   2 c, 6 c, 10 c, 14 c,   3 c, 7 c, 11 c, 15 c,
0 c, 5 c, 10 c, 15 c,   1 c, 6 c, 11 c, 12 c,   2 c, 7 c,  8 c, 13 c,   3 c, 4 c,  9 c, 14 c,

: start-cipher ( key nonce first-block -- )
  cipher cipher-counter l!  cipher cipher-nonce 12 move  cipher cipher-key 32 move
  s" expand 32-byte k" cipher cipher-words swap move ;

: clear-cipher ( -- ) cipher cipher-size erase ;

code mix-with-cipher ( address length -- )
  mov r12, cipher
  cmp qword [rbp], 0
  je .done
.block:
  xor esi, esi
.copy:
  mov rax, [r12 + rsi*8]
  mov [r12 + rsi*8 + 64], rax
  inc esi
  cmp esi, 8
  jb .copy
  mov r14d, 10
.rounds:
  mov r13, quarter-rounds
  mov r10d, 8
.quarter:
  movzx esi, byte [r13]
  movzx edi, byte [r13 + 1]
  movzx r8d, byte [r13 + 2]
  movzx r9d, byte [r13 + 3]
  mov eax, [r12 + rsi*4 + 64]
  mov ebx, [r12 + rdi*4 + 64]
  mov ecx, [r12 + r8*4 + 64]
  mov edx, [r12 + r9*4 + 64]
  add eax, ebx
  xor edx, eax
  rol edx, 16
  add ecx, edx
  xor ebx, ecx
  rol ebx, 12
  add eax, ebx
  xor edx, eax
  rol edx, 8
  add ecx, edx
  xor ebx, ecx
  rol ebx, 7
  mov [r12 + rsi*4 + 64], eax
  mov [r12 + rdi*4 + 64], ebx
  mov [r12 + r8*4 + 64], ecx
  mov [r12 + r9*4 + 64], edx
  add r13, 4
  dec r10d
  jnz .quarter
  dec r14d
  jnz .rounds
  xor esi, esi
.add:                                    ; Without this, the rounds could be calculated backwards.
  mov eax, [r12 + rsi*4]
  add [r12 + rsi*4 + 64], eax
  inc esi
  cmp esi, 16
  jb .add
  inc dword [r12 + 48]
  mov rdi, [rbp + 8]
  mov rcx, [rbp]
  xor esi, esi
  cmp rcx, 64
  jb .rest
.mix:
  mov rax, [r12 + rsi*8 + 64]
  xor [rdi + rsi*8], rax
  inc esi
  cmp esi, 8
  jb .mix
  add qword [rbp + 8], 64
  sub qword [rbp], 64
  jnz .block
  jmp .done
.rest:
  mov al, [r12 + rsi + 64]
  xor [rdi + rsi], al
  inc esi
  cmp esi, ecx
  jb .rest
.done:
  add rbp, 16
  ret
end-code
