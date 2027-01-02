\ Images in another size. A step says how many pixels of the image belong to one of the result, in units of 1/65536.

65536 constant same-size
: up-to ( n size -- n ) tuck 1- + swap / ;               \ how many of this size are needed for N
: scaled ( n step -- n ) >r same-size r> */ 1 max ;      \ how many pixels N pixels become
: step-for { width height most-width most-height -- step } \ so that all of it fits
  width same-size * most-width up-to  height same-size * most-height up-to  max ;

\ For a larger image, each pixel is repeated.
code repeat-pixels ( source address count first step -- )
  dpop r8
  dpop rax
  dpop rcx
  dpop rdi
  dpop rsi
.pixel:
  mov rdx, rax
  shr rdx, 16
  mov edx, [rsi + rdx*4]
  mov [rdi], edx
  add rdi, 4
  add rax, r8
  dec rcx
  jnz .pixel
  ret
end-code
\ For a smaller one, it is the average of a rectangle. This also works if the image only gets smaller in one direction. ROW is the number of bytes from one row of the image to the next.
code average-pixels ( source row rows address count first step -- )
  dpop r8
  dpop r9
  dpop r10
  dpop rdi
  dpop r11
  dpop r12
  dpop rsi
  push r10                               ; how many pixels are left
.pixel:
  mov r13, r9
  shr r13, 16
  add r9, r8
  mov r14, r9
  shr r14, 16
  sub r14, r13                           ; how many columns, and at least one, for a step below 65536
  jnz .some
  inc r14
.some:
  lea r13, [rsi + r13*4]
  mov r15, r11
  xor ebx, ebx                           ; the sums of red and blue, 32 bits each
  xor r10d, r10d                         ; the sum of green
.row:
  xor ecx, ecx
.column:
  mov eax, [r13 + rcx*4]
  mov edx, eax
  shr edx, 8
  movzx edx, dl
  add r10d, edx
  mov edx, eax
  and eax, $ff0000
  shl rax, 16
  movzx edx, dl
  or rax, rdx
  add rbx, rax
  inc rcx
  cmp rcx, r14
  jb .column
  add r13, r12
  dec r15
  jnz .row
  mov rcx, r14
  imul rcx, r11                          ; how many pixels
  mov rax, $100000000
  xor edx, edx
  div rcx
  inc rax                                ; dividing by this number is multiplying by that
  shr rcx, 1                             ; for rounding
  mov r14d, ebx
  shr rbx, 32
  add rbx, rcx
  imul rbx, rax
  shr rbx, 32
  add r14, rcx
  imul r14, rax
  shr r14, 32
  add r10, rcx
  imul r10, rax
  shr r10, 32
  shl ebx, 16
  shl r10d, 8
  or ebx, r10d
  or ebx, r14d
  mov [rdi], ebx
  add rdi, 4
  dec qword [rsp]
  jnz .pixel
  pop rax
  ret
end-code

\ The part of the scaled image that is wanted. All processors work on its rows, so these are values.
0 value scale-from  0 value scale-wide  0 value scale-high
0 value scale-step  0 value scale-across   \ downwards and to the right
0 value part-left  0 value part-top  0 value part-wide  0 value part-to
: scale-row { n | y -- }
  part-top n + scale-step * to y
  scale-step same-size <  scale-across same-size < and if
    scale-from  y 16 rshift scale-high 1- min scale-wide * 4 * +  part-to n part-wide * 4 * +  part-wide
    part-left scale-across *  scale-across  repeat-pixels exit
  then
  scale-from  y 16 rshift scale-high 1- min scale-wide * 4 * +  scale-wide 4 *
  y scale-step + 16 rshift scale-high min  y 16 rshift -  1 max  part-to n part-wide * 4 * +  part-wide
  part-left scale-across *  scale-across  average-pixels ;
\ LEFT and TOP are in pixels of the result, which has to be inside the scaled image.
: scale-image ( pixels width height step left top address part-width part-height -- )
  { from width height step left top address part-width part-height }
  from to scale-from  width to scale-wide  height to scale-high  step to scale-step
  step width same-size * min to scale-across
  left to part-left  top to part-top  part-width to part-wide  address to part-to
  part-width 0> part-height 0> and if part-height 0 ['] scale-row shared-loop then ;
\ Exactly to this size, which can change the proportions
: stretch-image { from width height address new-width new-height -- }
  from to scale-from  width to scale-wide  height to scale-high
  width same-size * new-width 1 max / 1 max to scale-across  height same-size * new-height 1 max / 1 max to scale-step
  0 to part-left  0 to part-top  new-width to part-wide  address to part-to
  new-width 0> new-height 0> and if new-height 0 ['] scale-row shared-loop then ;

export same-size up-to scaled step-for scale-image stretch-image
