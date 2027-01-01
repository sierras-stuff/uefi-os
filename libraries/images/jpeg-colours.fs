\ From the samples of a JPEG to pixels, one row at a time

\ A component can have fewer samples than the image has pixels, as eyes see colours less sharply than brightness. The step is in
\ units of 1/65536.
code repeat-samples ( source address count step -- )
  dpop r8
  dpop rcx
  dpop rdi
  dpop rsi
  xor eax, eax
.sample:
  mov rdx, rax
  shr rdx, 16
  mov dl, [rsi + rdx]
  mov [rdi], dl
  inc rdi
  add rax, r8
  dec rcx
  jnz .sample
  ret
end-code

\ Most images have brightness, and two samples that say how blue and how red it is.
code colours>pixels ( bright blue red address count -- )
  dpop rcx
  dpop rdi
  dpop r10
  dpop r9
  dpop r8
.pixel:
  movzx eax, byte [r8]
  movzx ebx, byte [r9]
  movzx edx, byte [r10]
  sub ebx, 128
  sub edx, 128
  imul r11d, edx, 91881
  add r11d, 32768
  sar r11d, 16
  add r11d, eax
  call .limit
  mov r12d, r11d
  imul r11d, ebx, -22554
  imul edx, edx, -46802
  lea r11d, [r11 + rdx + 32768]
  sar r11d, 16
  add r11d, eax
  call .limit
  shl r12d, 8
  or r12d, r11d
  imul r11d, ebx, 116130
  add r11d, 32768
  sar r11d, 16
  add r11d, eax
  call .limit
  shl r12d, 8
  or r12d, r11d
  mov [rdi], r12d
  inc r8
  inc r9
  inc r10
  add rdi, 4
  dec rcx
  jnz .pixel
  ret
.limit:                                  ; from 0 to 255
  cmp r11d, 255
  jbe .inside
  sar r11d, 31
  not r11d
  movzx r11d, r11b
.inside:
  ret
end-code
code join-samples ( red green blue address count -- )
  dpop rcx
  dpop rdi
  dpop r10
  dpop r9
  dpop r8
  xor ebx, ebx
.pixel:
  movzx eax, byte [r8 + rbx]
  shl eax, 8
  mov al, [r9 + rbx]
  shl eax, 8
  mov al, [r10 + rbx]
  mov [rdi + rbx*4], eax
  inc rbx
  cmp rbx, rcx
  jb .pixel
  ret
end-code
\ Images for printing have the colours of ink, and a fourth component for black. The masks are 255 for what is upside down.
code darken-pixels ( samples address count colour-mask black-mask -- )
  dpop r9
  dpop r8
  dpop rcx
  dpop rdi
  dpop rsi
.pixel:
  movzx ebx, byte [rsi]
  xor ebx, r9d
  mov r10d, 3
.part:
  movzx eax, byte [rdi]
  xor eax, r8d
  imul eax, ebx
  add eax, 128
  mov edx, eax
  shr edx, 8
  add eax, edx
  shr eax, 8
  mov [rdi], al
  inc rdi
  dec r10d
  jnz .part
  inc rdi
  inc rsi
  dec rcx
  jnz .pixel
  ret
end-code
code exchange-ends ( address count -- ) \ for a screen with red in the lowest byte
  dpop rcx
  dpop rdi
.pixel:
  mov eax, [rdi]
  bswap eax
  shr eax, 8
  mov [rdi], eax
  add rdi, 4
  dec rcx
  jnz .pixel
  ret
end-code
code take-pixels ( source step address count -- ) \ The step is in bytes, and can be negative.
  dpop rcx
  dpop rdi
  dpop rdx
  dpop rsi
.pixel:
  mov eax, [rsi]
  mov [rdi], eax
  add rsi, rdx
  add rdi, 4
  dec rcx
  jnz .pixel
  ret
end-code
