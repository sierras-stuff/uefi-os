\ The blocks of a JPEG: reading their numbers, and turning these into 8 * 8 samples. An image has up to four components, such as
\ brightness and two for the colour, and each of them has its own blocks.

structure
  cell: component-id
  cell: component-across                 \ how many blocks of it a group has, in each direction
  cell: component-down
  cell: component-blocks                 \ the numbers of all blocks, 128 bytes for each
  cell: component-wide                   \ how many blocks there are for a row
  cell: component-high
  cell: component-own-wide               \ the same without those that only fill the last group
  cell: component-own-high
  cell: component-average                \ of the last block. Only the difference to it is in the file.
  cell: component-average-codes
  cell: component-rest-codes
  cell: component-table                  \ which table of factors it uses
  cell: component-known                  \ whether they have been copied, as later tables can have the same number
  cell: component-samples
  64 4 * bytes: component-factors
end-structure component-size

\ The numbers come in an order that goes from corner to corner, so that the zeros are at the end.
create diagonal-order
  0 c, 1 c, 8 c, 16 c, 9 c, 2 c, 3 c, 10 c,  17 c, 24 c, 32 c, 25 c, 18 c, 11 c, 4 c, 5 c,
  12 c, 19 c, 26 c, 33 c, 40 c, 48 c, 41 c, 34 c,  27 c, 20 c, 13 c, 6 c, 7 c, 14 c, 21 c, 28 c,
  35 c, 42 c, 49 c, 56 c, 57 c, 50 c, 43 c, 36 c,  29 c, 22 c, 15 c, 23 c, 30 c, 37 c, 44 c, 51 c,
  58 c, 59 c, 52 c, 45 c, 38 c, 31 c, 39 c, 46 c,  53 c, 60 c, 61 c, 54 c, 47 c, 55 c, 62 c, 63 c,

\ ---- Reading a block. In a progressive JPEG, each scan only has some of the numbers, or one more bit of them.

variable scan-first  variable scan-last  \ which numbers
variable scan-low                        \ how many of their lowest bits come in later scans
variable ended-blocks                    \ how many blocks from here on have nothing more in this scan

code read-whole ( block component -- )
  dpop r10
  dpop rdi
  mov rsi, [scan-data]
  mov r8, [scan-place]
  mov r9, [r10 + component-average-codes]
  call next-symbol
  and eax, 15
  jz .same
  mov ecx, eax
  call next-value
  movsxd rax, eax
  add [r10 + component-average], rax
.same:
  mov rax, [r10 + component-average]
  mov [rdi], ax
  mov r9, [r10 + component-rest-codes]
  mov r11d, 1
.next:
  call next-symbol
  mov ecx, eax
  shr eax, 4                             ; so many zeros
  and ecx, 15                            ; then a number with so many bits
  jz .zeros
  add r11d, eax
  cmp r11d, 63
  ja .wrong
  call next-value
  mov rbx, diagonal-order
  movzx ebx, byte [rbx + r11]
  mov [rdi + rbx*2], ax
  inc r11d
  cmp r11d, 63
  jbe .next
  jmp .end
.zeros:
  cmp eax, 15                            ; 16 zeros, or nothing else in this block
  jne .end
  add r11d, 16
  cmp r11d, 63
  jbe .next
  jmp .end
.wrong:
  mov qword [codes-wrong], 1
.end:
  mov [scan-place], r8
  ret
end-code

code read-average ( block component -- )
  dpop r10
  dpop rdi
  mov rsi, [scan-data]
  mov r8, [scan-place]
  mov r9, [r10 + component-average-codes]
  call next-symbol
  and eax, 15
  jz .same
  mov ecx, eax
  call next-value
  movsxd rax, eax
  add [r10 + component-average], rax
.same:
  mov rax, [r10 + component-average]
  mov rcx, [scan-low]
  shl eax, cl
  mov [rdi], ax
  mov [scan-place], r8
  ret
end-code
code read-average-bit ( block component -- )
  dpop r10
  dpop rdi
  mov rsi, [scan-data]
  mov r8, [scan-place]
  call next-bit
  jnc .end
  mov eax, 1
  mov rcx, [scan-low]
  shl eax, cl
  or [rdi], ax
.end:
  mov [scan-place], r8
  ret
end-code

code read-rest ( block component -- )
  dpop r10
  dpop rdi
  cmp qword [ended-blocks], 0
  je .read
  dec qword [ended-blocks]
  ret
.read:
  mov rsi, [scan-data]
  mov r8, [scan-place]
  mov r9, [r10 + component-rest-codes]
  mov r11, [scan-first]
  mov r12, [scan-last]
.next:
  call next-symbol
  mov ecx, eax
  shr eax, 4
  and ecx, 15
  jz .zeros
  add r11, rax
  cmp r11, r12
  ja .wrong
  call next-value
  mov rcx, [scan-low]
  shl eax, cl
  mov rbx, diagonal-order
  movzx ebx, byte [rbx + r11]
  mov [rdi + rbx*2], ax
  inc r11
  cmp r11, r12
  jbe .next
  jmp .end
.zeros:
  cmp eax, 15
  je .sixteen
  mov ecx, eax                           ; The bits that follow say how many blocks end here.
  mov r13d, 1
  shl r13d, cl
  test ecx, ecx
  jz .one
  add r8, rcx
  neg ecx
  shr rdx, cl
  add r13, rdx
.one:
  dec r13
  mov [ended-blocks], r13
  jmp .end
.sixteen:
  add r11, 16
  cmp r11, r12
  jbe .next
  jmp .end
.wrong:
  mov qword [codes-wrong], 1
.end:
  mov [scan-place], r8
  ret
end-code

\ The numbers that are not 0 yet have one bit each. Between these bits are the codes for those that begin in this scan, which
\ are 1 or -1 there. The zeros before one do not count the numbers that have begun already.
code read-rest-bits ( block component -- )
  dpop r10
  dpop rdi
  mov rsi, [scan-data]
  mov r8, [scan-place]
  mov r9, [r10 + component-rest-codes]
  mov r11, [scan-first]
  mov r12, [scan-last]
  mov rcx, [scan-low]
  mov r13d, 1
  shl r13d, cl
  cmp qword [ended-blocks], 0
  jne .ended
.next:
  call next-symbol
  mov r15d, eax
  shr r15d, 4
  xor r14d, r14d
  and eax, 15
  jnz .new
  cmp r15d, 15
  je .skip
  mov ecx, r15d
  mov ebx, 1
  shl ebx, cl
  test ecx, ecx
  jz .one
  add r8, rcx
  neg ecx
  shr rdx, cl
  add rbx, rdx
.one:
  mov [ended-blocks], rbx
  jmp .ended
.new:
  mov r14d, r13d
  call next-bit
  jc .skip
  neg r14d
.skip:
  mov rbx, diagonal-order
  movzx ebx, byte [rbx + r11]
  lea rbx, [rdi + rbx*2]
  cmp word [rbx], 0
  je .zero
  call .adjust
  jmp .after
.zero:
  dec r15d
  js .place
.after:
  inc r11
  cmp r11, r12
  jbe .skip
  jmp .end
.place:
  mov [rbx], r14w
  inc r11
  cmp r11, r12
  jbe .next
  jmp .end
.ended:
  cmp r11, r12
  ja .last
  mov rbx, diagonal-order
  movzx ebx, byte [rbx + r11]
  lea rbx, [rdi + rbx*2]
  inc r11
  cmp word [rbx], 0
  je .ended
  call .adjust
  jmp .ended
.last:
  dec qword [ended-blocks]
.end:
  mov [scan-place], r8
  ret
.adjust:                                 ; a number that is not 0, which moves away from 0
  call next-bit
  jnc .kept
  movsx eax, word [rbx]
  test eax, r13d
  jnz .kept
  test eax, eax
  js .negative
  add [rbx], r13w
  ret
.negative:
  sub [rbx], r13w
.kept:
  ret
end-code

\ ---- From numbers to samples: the inverse cosine transform. It works on the eight columns and then on the eight rows, with
\ the steps of Loeffler, Ligtenberg and Moschytz. Fractions are whole numbers of 1/8192. Rounding is the same as in the library
\ of the Independent JPEG Group, so the samples are equal to what most programs show.

code block>samples ( block factors address row-bytes -- )
  dpop r9
  dpop r8
  dpop rdx
  dpop rsi
  sub rsp, 272                           ; 64 numbers, the address, and the number of bytes to the next row
  mov [rsp + 256], r8
  mov [rsp + 264], r9
  xor ecx, ecx
  xor ebx, ebx
.factor:
  movsx eax, word [rsi + rcx*2]
  imul eax, [rdx + rcx*4]
  mov [rsp + rcx*4], eax
  test ecx, ecx
  jz .first
  or ebx, eax
.first:
  inc ecx
  cmp ecx, 64
  jb .factor
  test ebx, ebx
  jnz .transform
  mov eax, [rsp]                         ; Only the average is there, so all samples are the same.
  add eax, 1028
  sar eax, 3
  mov ecx, eax
  sar ecx, 31
  not ecx
  cmp eax, 255
  cmova eax, ecx
  movzx eax, al
  mov rcx, $101010101010101
  imul rax, rcx
  mov ecx, 8
.same:
  mov [r8], rax
  add r8, r9
  dec ecx
  jnz .same
  add rsp, 272
  ret
.transform:
  mov rdi, rsp
.column:
  mov r8d, [rdi]
  mov r9d, [rdi + 32]
  mov r10d, [rdi + 64]
  mov r11d, [rdi + 96]
  mov r12d, [rdi + 128]
  mov r13d, [rdi + 160]
  mov r14d, [rdi + 192]
  mov r15d, [rdi + 224]
  call .eight
  lea eax, [r8 + r9 + 1024]
  sar eax, 11
  mov [rdi], eax
  sub r8d, r9d
  add r8d, 1024
  sar r8d, 11
  mov [rdi + 224], r8d
  lea eax, [r10 + r11 + 1024]
  sar eax, 11
  mov [rdi + 32], eax
  sub r10d, r11d
  add r10d, 1024
  sar r10d, 11
  mov [rdi + 192], r10d
  lea eax, [r12 + r13 + 1024]
  sar eax, 11
  mov [rdi + 64], eax
  sub r12d, r13d
  add r12d, 1024
  sar r12d, 11
  mov [rdi + 160], r12d
  lea eax, [r14 + r15 + 1024]
  sar eax, 11
  mov [rdi + 96], eax
  sub r14d, r15d
  add r14d, 1024
  sar r14d, 11
  mov [rdi + 128], r14d
  add rdi, 4
  lea rax, [rsp + 32]
  cmp rdi, rax
  jb .column
  mov rdi, rsp
  mov rsi, [rsp + 256]
.row:
  mov r8d, [rdi]
  mov r9d, [rdi + 4]
  mov r10d, [rdi + 8]
  mov r11d, [rdi + 12]
  mov r12d, [rdi + 16]
  mov r13d, [rdi + 20]
  mov r14d, [rdi + 24]
  mov r15d, [rdi + 28]
  call .eight
  mov ebx, $2020000                      ; 128 and a half
  add r8d, ebx
  add r10d, ebx
  add r12d, ebx
  add r14d, ebx
  lea eax, [r8 + r9]
  call .store
  lea eax, [r10 + r11]
  call .store
  lea eax, [r12 + r13]
  call .store
  lea eax, [r14 + r15]
  call .store
  mov eax, r14d
  sub eax, r15d
  call .store
  mov eax, r12d
  sub eax, r13d
  call .store
  mov eax, r10d
  sub eax, r11d
  call .store
  mov eax, r8d
  sub eax, r9d
  call .store
  sub rsi, 8
  add rsi, [rsp + 264]
  add rdi, 32
  lea rax, [rsp + 256]
  cmp rdi, rax
  jb .row
  add rsp, 272
  ret
.store:
  sar eax, 18
  mov ecx, eax                           ; If it is negative, 0 takes its place, and 255 if it is too large.
  sar ecx, 31
  not ecx
  cmp eax, 255
  cmova eax, ecx
  mov [rsi], al
  inc rsi
  ret
.eight:                                  ; R8 to R15. Each result is the sum or the difference of two of them.
  lea eax, [r10 + r14]
  imul eax, eax, 4433
  imul ebx, r14d, -15137
  add ebx, eax
  imul ecx, r10d, 6270
  add ecx, eax
  lea edx, [r8 + r12]
  shl edx, 13
  sub r8d, r12d
  shl r8d, 13
  lea r10d, [r8 + rbx]
  mov r12d, r8d
  sub r12d, ebx
  lea r8d, [rdx + rcx]
  mov r14d, edx
  sub r14d, ecx
  push rsi
  lea eax, [r15 + r9]
  lea ebx, [r13 + r11]
  lea ecx, [r15 + r11]
  lea edx, [r13 + r9]
  lea esi, [rcx + rdx]
  imul esi, esi, 9633
  imul eax, eax, -7373
  imul ebx, ebx, -20995
  imul ecx, ecx, -16069
  add ecx, esi
  imul edx, edx, -3196
  add edx, esi
  pop rsi
  imul r15d, r15d, 2446
  add r15d, eax
  add r15d, ecx
  imul r13d, r13d, 16819
  add r13d, ebx
  add r13d, edx
  imul r11d, r11d, 25172
  add r11d, ebx
  add r11d, ecx
  imul r9d, r9d, 12299
  add r9d, eax
  add r9d, edx
  ret
end-code
