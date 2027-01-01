\ Turning the numbers of a file into pixels. This is the same for several formats: the numbers are either places in a
\ table of colours, or the parts red, green and blue, maybe with one that says how much of the background is visible.

$ff0000 colour>pixel 255 = constant red-low    \ whether the screen has red in the lowest byte

\ ---- With a table

256 4 * buffer: colours                  \ the pixels for the numbers from 0 to 255
variable pixel-step  4 pixel-step !      \ how many bytes one pixel is after the other

\ Each number has 1, 2, 4 or 8 bits, and the first one is in the highest bits.
code numbers>pixels ( source address count bits -- )
  dpop r8
  dpop r9
  dpop rdi
  dpop rsi
  mov r10, [pixel-step]
  mov r11, colours
  mov ecx, r8d
  mov r12d, 1
  shl r12d, cl
  dec r12d                               ; the bits of one number
  xor ecx, ecx                           ; how many bits of the byte are left
  test r9, r9
  jle .end
.pixel:
  test ecx, ecx
  jnz .have
  movzx edx, byte [rsi]
  inc rsi
  mov ecx, 8
.have:
  sub ecx, r8d
  mov eax, edx
  shr eax, cl
  and eax, r12d
  mov eax, [r11 + rax*4]
  mov [rdi], eax
  add rdi, r10
  dec r9
  jnz .pixel
.end:
  ret
end-code

\ Mixes a colour with the background. OPAQUE is from 0, where only the background is visible, to 255.
: mix-part { front back opaque -- part } front opaque * back 255 opaque - * + 127 + 255 / ;
: mix-colours { front back opaque | mixed -- colour }
  24 0 do
    front i rshift 255 and  back i rshift 255 and  opaque mix-part  i lshift  mixed or to mixed
  8 +loop mixed ;
: set-colour ( colour opaque n -- ) >r
  image-background swap mix-colours colour>pixel  colours r> 4 * + l! ;
: grey ( n -- colour ) $10101 * ;
: fill-greys { bits | most -- } \ from black to white
  1 bits lshift 1- to most  most 1+ 0 do i 255 * most / grey 255 i set-colour loop ;

\ ---- With parts. Each has one byte, and its place in the group of a pixel is in one of these.

variable red-at  variable green-at  variable blue-at
variable opaque-at                       \ or -1 if there is none
variable group-size                      \ the bytes from one pixel to the next
\ A PNG can have one colour that stands for the background. KEY-MASK has the bits to compare. If it is 0, and KEY is not,
\ no colour does.
variable key  variable key-mask
: no-key ( -- ) 1 key !  0 key-mask ! ;
: parts-at ( red green blue opaque size -- )
  group-size !  opaque-at !  red-low if swap rot then  blue-at !  green-at !  red-at !  no-key ;

code parts>pixels ( source address count -- )
  dpop r15
  dpop rdi
  dpop rsi
  test r15, r15
  jle .end
.pixel:
  mov rax, [rsi]                         ; Seven bytes after the last group have to be readable.
  and rax, [key-mask]
  cmp rax, [key]
  je .next                               ; The background is there already.
  mov rax, [red-at]
  movzx r8d, byte [rsi + rax]
  mov rax, [green-at]
  movzx r9d, byte [rsi + rax]
  mov rax, [blue-at]
  movzx r10d, byte [rsi + rax]
  mov rax, [opaque-at]
  test rax, rax
  js .store
  movzx ecx, byte [rsi + rax]
  cmp ecx, 255
  je .store
  test ecx, ecx
  jz .next
  mov ebx, 255
  sub ebx, ecx
  mov edx, [rdi]                         ; the background
  imul r10d, ecx
  movzx eax, dl
  imul eax, ebx
  lea eax, [rax + r10 + 128]             ; A division by 255 is two shifts and two additions.
  mov r10d, eax
  shr r10d, 8
  add r10d, eax
  shr r10d, 8
  shr edx, 8
  imul r9d, ecx
  movzx eax, dl
  imul eax, ebx
  lea eax, [rax + r9 + 128]
  mov r9d, eax
  shr r9d, 8
  add r9d, eax
  shr r9d, 8
  shr edx, 8
  imul r8d, ecx
  movzx eax, dl
  imul eax, ebx
  lea eax, [rax + r8 + 128]
  mov r8d, eax
  shr r8d, 8
  add r8d, eax
  shr r8d, 8
.store:
  shl r8d, 16
  shl r9d, 8
  or r8d, r9d
  or r8d, r10d
  mov [rdi], r8d
.next:
  add rsi, [group-size]
  add rdi, [pixel-step]
  dec r15
  jnz .pixel
.end:
  ret
end-code
