\ The codes in JPEG files (ITU T.81). An image consists of blocks with 8 * 8 numbers, which say how much of 64 patterns
\ a block has. Most of them are 0, and the others small. A code says how many zeros come first and how many bits the next number
\ has, and these bits follow.

\ ---- Reading bits. Here each byte begins with its highest one.

variable scan-data                       \ 600 bytes behind the end have to be readable
variable scan-bits                       \ how many there are
variable scan-place                      \ how many have been read

\ A table has an entry for every number that the next 16 bits can be: what the code that they begin with means, and above
\ these 8 bits its length, which is 0 if there is no such code. Most codes are short, so a small table for the first 10 bits comes
\ first, as it stays in the cache of the processor.
2048 constant short-entries  131072 constant long-entries
short-entries long-entries + constant codes-bytes
0 value jpeg-codes                       \ the 8 tables
: nth-codes ( n -- codes ) codes-bytes * jpeg-codes + ;  \ the first four for averages, and the others for the rest
code fill-halves ( n address count -- )
  dpop rcx
  dpop rdi
  dpop rax
  rep stosw
  ret
end-code
: short-from-long { codes | entry -- } \ A longer code has no entry here.
  1024 0 do
    codes short-entries + i 128 * + w@ to entry
    entry 8 rshift 10 > if 0 to entry then  entry codes i 2* + w!
  loop ;
: make-jpeg-codes { counts codes | symbols place room -- } \ After the 16 numbers of codes come the meanings.
  counts 16 + to symbols
  codes codes-bytes erase
  16 0 do
    65536 i 1+ rshift to room            \ the entries of one code
    counts i + c@ 0 ?do
      place room + 65536 > damaged-if
      symbols c@ j 1+ 8 lshift or  codes short-entries + place 2* +  room  fill-halves
      room +to place  1 +to symbols
    loop
  loop codes short-from-long ;

\ ---- Shared by the words for blocks. RSI is SCAN-DATA and R8 the place. The bits from there on are in the highest ones of RDX
\ afterwards.

code look-ahead ( -- )
  mov rax, r8
  shr rax, 3
  mov rdx, [rsi + rax]
  bswap rdx
  mov ecx, r8d
  and ecx, 7
  shl rdx, cl
  ret
end-code
variable codes-wrong                     \ whether bits came that no code begins with
code next-symbol ( -- ) \ R9 is the table. What the code means is in EAX afterwards, and RDX begins with the bits after it.
  call look-ahead
  mov rax, rdx
  shr rax, 54
  movzx eax, word [r9 + rax*2]
  test eax, eax
  jnz .found
  mov rax, rdx
  shr rax, 48
  movzx eax, word [r9 + rax*2 + short-entries]
  test eax, eax
  jnz .found
  mov qword [codes-wrong], 1             ; 0 ends the block.
.found:
  mov ecx, eax
  shr ecx, 8
  add r8, rcx
  shl rdx, cl
  movzx eax, al
  ret
end-code
code next-value ( -- ) \ Takes as many bits of RDX as ECX says, which are 1 or more, into EAX. A 0 at the beginning means a negative number.
  add r8, rcx
  mov ebx, ecx
  mov rax, rdx
  neg ecx                                ; The processor only looks at six bits of this, so it is 64 - ECX.
  shr rax, cl
  test rdx, rdx
  js .end
  mov ecx, ebx
  mov edx, -1
  shl edx, cl
  lea eax, [rax + rdx + 1]
.end:
  ret
end-code
code next-bit ( -- ) \ sets the carry flag to it
  mov rax, r8
  shr rax, 3
  movzx eax, byte [rsi + rax]
  mov ecx, r8d
  not ecx
  and ecx, 7
  bt eax, ecx
  inc r8
  ret
end-code
