\ Poly1305 (RFC 8439) calculates a tag of 16 bytes from data and a key of 32 bytes. Whoever changes the data cannot calculate the new tag
\ without the key. A key may only be used once.
\
\   key start-tag  address length add-to-tag ...  result finish-tag
\
\ Each piece of 16 bytes is a number. It is added to the sum, which is then multiplied by the first half of the key. Everything is
\ calculated modulo 2^130 - 5, so what is above bit 130 is multiplied by 5 and added at the bottom.

16 constant tag-size
structure
  24 bytes: tag-sum                      \ 130 bits in three cells, with the lowest first
  16 bytes: tag-factor
  cell: tag-factor5                      \ the second cell of the factor, times 5/4
  16 bytes: tag-end                      \ the second half of the key, which is added at the end
  16 bytes: tag-rest                     \ the last piece, filled with zeros
end-structure tag-state-size
tag-state-size buffer: tag-state

\ The standard sets some bits of the factor to 0, so that no product below needs more than 128 bits.
: start-tag { key -- }
  tag-state tag-state-size erase
  key @ $0ffffffc0fffffff and  tag-state tag-factor !
  key 8 + @ $0ffffffc0ffffffc and  dup tag-state tag-factor 8 + !  dup 2 rshift + tag-state tag-factor5 !
  key 16 + tag-state tag-end 16 move ;

code add-pieces ( address count -- ) \ The count must not be 0.
  mov r12, tag-state
  mov rdi, [r12]
  mov rsi, [r12 + 8]
  mov r8, [r12 + 16]
  mov r9, [r12 + 24]
  mov r10, [r12 + 32]
  mov r11, [r12 + 40]
.piece:
  mov rax, [rbp + 8]
  add rdi, [rax]
  adc rsi, [rax + 8]
  adc r8, 1                              ; A 1 follows each piece, so zeros at its end count.
  mov rax, rdi
  mul r9
  mov rbx, rax
  mov r13, rdx
  mov rax, rsi
  mul r11
  add rbx, rax
  adc r13, rdx                           ; the lowest cell of the product, and what goes to the next one
  mov rax, rdi
  mul r10
  mov r14, rax
  mov rcx, rdx
  mov rax, rsi
  mul r9
  add r14, rax
  adc rcx, rdx
  mov rax, r8
  imul rax, r11
  add r14, rax
  adc rcx, 0
  add r14, r13
  adc rcx, 0
  imul r8, r9
  add r8, rcx
  mov rax, r8                            ; What is above bit 130 comes back at the bottom, five times.
  shr rax, 2
  lea rax, [rax + rax*4]
  and r8d, 3
  mov rdi, rbx
  mov rsi, r14
  add rdi, rax
  adc rsi, 0
  adc r8, 0
  add qword [rbp + 8], 16
  dec qword [rbp]
  jnz .piece
  mov [r12], rdi
  mov [r12 + 8], rsi
  mov [r12 + 16], r8
  add rbp, 16
  ret
end-code

\ If the length is no multiple of 16, zeros are added. So only the last text may have another length, and the length has to be a part of
\ the data as well, as in sealing.fs. Poly1305 alone would treat such an end in another way.
: add-to-tag { address length | rest -- }
  length 15 and to rest
  length 4 rshift ?dup if address swap add-pieces then
  rest if
    tag-state tag-rest 16 erase
    address length + rest -  tag-state tag-rest  rest move
    tag-state tag-rest 1 add-pieces
  then ;

code finish-sum ( -- ) \ The sum can still be 2^130 - 5 or more. Both possibilities are calculated, as a jump would take a different time.
  mov r12, tag-state
  mov rax, [r12]
  mov rcx, [r12 + 8]
  mov rdx, [r12 + 16]
  mov rsi, rax
  mov rdi, rcx
  add rsi, 5
  adc rdi, 0
  adc rdx, 0
  shr rdx, 2
  neg rdx                                ; all bits are 1 if the sum is too large, and 0 otherwise
  xor rsi, rax
  xor rdi, rcx
  and rsi, rdx
  and rdi, rdx
  xor rax, rsi
  xor rcx, rdi
  add rax, [r12 + 48]
  adc rcx, [r12 + 56]
  mov [r12], rax
  mov [r12 + 8], rcx
  ret
end-code

: finish-tag ( result -- ) finish-sum  tag-state tag-sum swap tag-size move  tag-state tag-state-size erase ;
