\ Drawing in pixels. Colours are $rrggbb. Whatever falls outside the screen is left out.
\
\ BOX and DRAW-TEXT draw straight to the screen, or to a canvas in memory that SHOW copies there,
\ which avoids flicker. They are machine code, because they handle every pixel.

system-words
new-wordlist driver-words

\ What the machine code needs to know. The first two groups of three have the same parts.
structure
  cell: area-pixels                      \ of the screen
  cell: area-row                         \ bytes from one row to the next, with padding
  cell: canvas-pixels                    \ of the canvas, whose rows have no padding
  cell: canvas-row
  cell: area-width
  cell: area-height
  cell: shown-pixels                     \ what SHOW last put on the screen
end-structure area-size
area-size buffer: area
screen              area area-pixels !   screen-stride 4 * area area-row !
0                   area canvas-pixels ! screen-width 4 *  area canvas-row !
screen-width        area area-width !    screen-height     area area-height !

kernel' display @ 20 + c@ constant red-first    \ 1 if red is in the lowest byte instead of blue
kernel' canvas_in_use constant canvas-in-use    \ C resets this after an error.
kernel' font_glyphs constant glyphs             \ 8 bytes for each character, see font.h

\ ---- Drawing

\ The start of the words below, which call this. It expects a colour in eax, and returns the pixel
\ for it there. It also returns the first pixel to draw to in rdi, the bytes of a row in rsi, and the
\ width and height in rcx and rdx.
code (target)
  mov ecx, red-first
  test ecx, ecx
  jz .ordered
  bswap eax
  shr eax, 8
.ordered:
  mov rdx, area
  mov rdi, [rdx]
  mov rsi, [rdx + 8]
  mov rcx, canvas-in-use
  cmp qword [rcx], 0
  je .chosen
  mov rdi, [rdx + 16]
  mov rsi, [rdx + 24]
.chosen:
  mov rcx, [rdx + 32]
  mov rdx, [rdx + 40]
  ret
end-code

code box ( colour x y width height -- )
  dpop r11
  dpop r10
  dpop r9
  dpop r8
  dpop rax
  call (target)
  cmp r8, rcx                            ; Sums cannot overflow after these checks.
  jge .done
  cmp r9, rdx
  jge .done
  test r10, r10
  jle .done
  test r11, r11
  jle .done
  test r8, r8                            ; Cut off what is left of the screen, and above it.
  jns .left_done
  add r10, r8
  xor r8d, r8d
.left_done:
  test r9, r9
  jns .top_done
  add r11, r9
  xor r9d, r9d
.top_done:
  sub rcx, r8                            ; The same on the right, and below
  cmp r10, rcx
  cmovg r10, rcx
  sub rdx, r9
  cmp r11, rdx
  cmovg r11, rdx
  test r10, r10
  jle .done
  test r11, r11
  jle .done
  imul r9, rsi
  add rdi, r9
  lea rdi, [rdi + r8*4]
  mov ecx, eax                           ; Two pixels fit in a register.
  shl rax, 32
  or rax, rcx
.row:
  mov rcx, rdi
  mov rdx, r10
  sub rdx, 8
  jl .rest
.eight:                                  ; Most of the time goes into this loop.
  mov [rcx], rax
  mov [rcx + 8], rax
  mov [rcx + 16], rax
  mov [rcx + 24], rax
  add rcx, 32
  sub rdx, 8
  jge .eight
.rest:
  add rdx, 8
  jz .next
.pixel:
  mov [rcx], eax
  add rcx, 4
  dec rdx
  jnz .pixel
.next:
  add rdi, rsi
  dec r11
  jnz .row
.done:
  ret
end-code
: pixel ( colour x y -- ) 1 1 box ;

\ Each pixel of a character becomes two by two on the screen, so 16 rows of pixels go through all of the
\ text. Bit 0 of a glyph's row is on the left.
code draw-text ( text length colour x y -- )
  dpop r9
  dpop r8
  dpop rax
  dpop r11
  dpop r10
  call (target)
  cmp r8, rcx
  jge .done
  cmp r9, rdx
  jge .done
  cmp r9, -16
  jle .done
  test r11, r11
  jle .done
  test r8, r8                            ; Skip the characters left of the screen.
  jns .right
  mov r13, r8
  neg r13
  shr r13, 4
  sub r11, r13
  jle .done
  add r10, r13
  shl r13, 4
  add r8, r13
.right:                                  ; and those on the right
  mov r13, rcx
  sub r13, r8
  add r13, 15
  shr r13, 4
  cmp r11, r13
  cmovg r11, r13
  mov r13, rcx                           ; r13 is the width from here on.
  sub rdx, r9                            ; Find the first and last of the 16 rows.
  mov ecx, 16
  cmp rdx, rcx
  cmovg rdx, rcx
  xor r14d, r14d
  mov rcx, r9
  neg rcx
  cmovns r14, rcx
  add r9, r14
  imul r9, rsi
  add rdi, r9
  push rbx
  push rdx
  push r8
  push r11
  push r10
.row:
  mov rbx, r14
  shr rbx, 1
  mov rcx, glyphs
  add rbx, rcx
  mov r10, [rsp]
  mov r11, [rsp + 8]
  mov r8, [rsp + 16]
.character:
  movzx ecx, byte [r10]
  sub ecx, 32
  cmp ecx, 95
  jb .printable
  mov ecx, 31                            ; a question mark
.printable:
  movzx edx, byte [rbx + rcx*8]
.bit:
  bsf ecx, edx
  jz .next
  lea r9d, [rdx - 1]
  and edx, r9d                           ; removes that bit
  lea rcx, [r8 + rcx*2]
  cmp rcx, r13                           ; As unsigned numbers, negative ones are too large.
  jae .second
  mov [rdi + rcx*4], eax
.second:
  inc rcx
  cmp rcx, r13
  jae .bit
  mov [rdi + rcx*4], eax
  jmp .bit
.next:
  inc r10
  add r8, 16
  dec r11
  jnz .character
  add rdi, rsi
  inc r14
  cmp r14, [rsp + 24]
  jb .row
  add rsp, 32
  pop rbx
.done:
  ret
end-code

\ ---- The canvas

false value show-all                     \ whether the screen may differ from what was shown

: canvas? ( -- flag ) canvas-in-use @ 0<> ;
: make-canvas { | bytes start -- }
  screen-width screen-height * 4 * 4095 + -4096 and to bytes
  screen if bytes 2* 4096 / pages to start then
  start 0= abort" there is no screen, or no memory for a canvas"
  start area canvas-pixels !  start bytes + area shown-pixels ! ;
: canvas ( flag -- )
  alone
  dup area canvas-pixels @ 0= and if make-canvas then
  >bool canvas-in-use !  true to show-all ;      \ Text may have changed the screen.

\ Makes every pixel differ from what was shown.
code forget-shown ( -- )
  mov rdx, area
  mov rcx, [rdx + 32]
  imul rcx, [rdx + 40]
  mov rsi, [rdx + 16]
  mov rdi, [rdx + 48]
  jmp .check
.pixel:
  mov eax, [rsi + rcx*4]
  not eax
  mov [rdi + rcx*4], eax
.check:
  dec rcx
  jns .pixel
  ret
end-code

\ Screen memory is slow, so this writes only the pixels that changed. Usually these are few, so what
\ takes the time is finding them. That is why it compares eight at once.
code show-changes ( -- )
  mov rdx, area
  mov r10, [rdx]
  mov r11, [rdx + 40]
  mov r8, [rdx + 16]
  mov r9, [rdx + 48]
  mov r13, [rdx + 32]
  push rbx
  push rdx
.row:
  xor ecx, ecx                           ; the pixel in this row
  mov rbx, 8                             ; where to stop comparing single ones
  cmp rbx, r13
  ja .rest
.block:
  mov rax, [r8 + rcx*4]
  mov rdx, [r8 + rcx*4 + 8]
  xor rax, [r9 + rcx*4]
  xor rdx, [r9 + rcx*4 + 8]
  or rax, rdx
  mov rdx, [r8 + rcx*4 + 16]
  xor rdx, [r9 + rcx*4 + 16]
  or rax, rdx
  mov rdx, [r8 + rcx*4 + 24]
  xor rdx, [r9 + rcx*4 + 24]
  or rax, rdx
  jnz .pixel
  mov rcx, rbx
.next:
  add rbx, 8
  cmp rbx, r13
  jbe .block
.rest:
  mov rbx, r13
  cmp rcx, rbx
  jae .row_done
.pixel:
  mov eax, [r8 + rcx*4]
  cmp eax, [r9 + rcx*4]
  je .same
  mov [r9 + rcx*4], eax
  mov [r10 + rcx*4], eax
.same:
  inc rcx
  cmp rcx, rbx
  jb .pixel
  cmp rcx, r13
  jb .next
.row_done:
  mov rdx, [rsp]
  mov rax, [rdx + 24]
  add r8, rax
  add r9, rax
  add r10, [rdx + 8]
  dec r11
  jnz .row
  pop rdx
  pop rbx
  ret
end-code

\ ---- The mouse pointer. It is on the canvas only while that is copied to the screen.

12 constant pointer-width
: row: ( "shape" -- ) \ the rest of the line, with blanks up to the width
  10 parse { text length }
  here pointer-width bl fill  text here length move  pointer-width allot ;
\ # is the outline, and . the inside.
create pointer-shape
row: #
row: ##
row: #.#
row: #..#
row: #...#
row: #....#
row: #.....#
row: #......#
row: #.......#
row: #........#
row: #.........#
row: #......#####
row: #...#..#
row: #..# #..#
row: #.#  #..#
row: ##    #..#
row: #     #..#
row:        ##
here pointer-shape - constant pointer-pixels  align
pointer-pixels 4 * buffer: under-pointer         \ what the pointer covers

\ Both take a pixel of the canvas and its number in the shape.
: cover ( address n -- )
  2dup 4 * under-pointer + swap l@ swap l!
  pointer-shape + c@ case
    [char] # of $000000 swap l! endof
    [char] . of $ffffff swap l! endof
    nip
  endcase ;
: uncover ( address n -- ) 4 * under-pointer + l@ swap l! ;
: at-pointer { x y xt | to-x to-y -- } \ runs it for each pixel of the pointer that is on the screen
  pointer-pixels 0 do
    x i pointer-width mod + to to-x  y i pointer-width / + to to-y
    to-x screen-width < to-y screen-height < and if
      to-y screen-width * to-x + 4 * area canvas-pixels @ +  i xt execute
    then
  loop ;

: show ( -- ) \ the canvas, with the mouse pointer on top
  undisturbed
  canvas? 0= if exit then
  mouse drop { x y }
  x y ['] cover at-pointer
  show-all if forget-shown false to show-all then  show-changes
  x y ['] uncover at-pointer ;

run-directly
public box draw-text pixel canvas? canvas show
