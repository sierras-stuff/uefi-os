\ Drawing in pixels. Colours are $rrggbb. Whatever falls outside the screen is left out.
\
\ BOX and DRAW-TEXT only add to a list. PAINT-ROWS draws what is in the list on a canvas in memory, which the driver
\ of the screen (drivers/graphics/graphics.fs) copies to the screen. This avoids flicker. Without a canvas, the driver
\ gets each command on its own and draws it on the screen. This is machine code, because it handles every pixel.
\
\ On a screen with small pixels, SCREEN-SCALE is more than 1. The canvas has the size that programs see, and
\ the driver enlarges it. So only the driver and the console know about this.

\ What the machine code needs to know. The kernel and each process have their own.
structure
  cell: canvas-pixels                    \ of the canvas, or 0
  cell: canvas-row                       \ bytes from one row to the next
  cell: area-width
  cell: area-height
  cell: list-start                       \ what has yet to be drawn on the canvas
  cell: list-end
  cell: list-limit                       \ from here on, there may be no room for another text
end-structure area-size
area-size buffer: area
area area-size erase
: measure-area ( -- ) \ after a change of the scale, too
  screen-width 4 *  area canvas-row !  screen-width area area-width !  screen-height area area-height ! ;
measure-area

kernel' display @ 20 + c@ constant red-first    \ 1 if red is in the lowest byte instead of blue
kernel' canvas_in_use constant canvas-in-use    \ C resets this after an error.
kernel' font_glyphs constant glyphs             \ 8 bytes for each character, see font.h

\ ---- Drawing in some of the rows. The words with an address in rdi draw there. They also expect
\ the bytes of a row in rsi, the pixel in eax, and in r13 and r14 the first row and the one after
\ the last. They keep rbx, r13 and r14.

\ A box with x, y, width and height in r8 to r11. It has been cut off at the sides of the screen.
code (fill)
  cmp r9, r13
  jge .top_done
  sub r11, r13
  add r11, r9
  mov r9, r13
.top_done:
  mov rdx, r14
  sub rdx, r9
  cmp r11, rdx
  cmovg r11, rdx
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

\ A text with its place in r8 and r9, its address in r10, its length in r11, and the width of the
\ screen in rcx. Each pixel of a character becomes two by two on the screen, so 16 rows of pixels go
\ through all of the text. Bit 0 of a glyph's row is on the left.
code (glyphs)
  push rbx
  push r13
  push r14
  sub r14, r9                            ; Find the first and last of the 16 rows.
  cmp r14, 16
  jle .bottom_done
  mov r14d, 16
.bottom_done:
  sub r13, r9
  jns .top_done
  xor r13d, r13d
.top_done:
  cmp r13, r14
  jge .done
  add r9, r13
  imul r9, rsi
  add rdi, r9
  push r14
  push r8
  push r11
  push r10
  mov r14, r13                           ; the row, and from here on the width in r13
  mov r13, rcx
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
.done:
  pop r14
  pop r13
  pop rbx
  ret
end-code

\ ---- The list of what has yet to be drawn on the canvas

structure
  l: command-size                        \ in bytes, up to the next one
  l: command-pixel
  l: command-length                      \ of a text, or 0 for a box
  l: command-x
  l: command-y
  l: command-unused
  l: command-width                       \ of a box. A text has its characters here instead.
  l: command-height
end-structure command-bytes

\ In the picture of a window, a command can also be an image: pixels that the process has in its memory. COPY-IMAGE
\ (kernel/graphics/canvas.fs) copies them, so there are none in the list of the canvas.
$ffffffff constant image-length          \ marks one
structure
  command-bytes bytes: image-command     \ like a box
  cell: image-source
  cell: image-row                        \ bytes from one row to the next
end-structure image-bytes

$80000 constant list-bytes

code (paint-rows)
  push rbx
  mov rdx, area
  mov rbx, [rdx + list-start]
.command:
  mov rdx, area
  cmp rbx, [rdx + list-end]
  jae .done
  mov rdi, [rdx + canvas-pixels]
  mov rsi, [rdx + canvas-row]
  mov eax, [rbx + command-pixel]
  movsxd r8, dword [rbx + command-x]
  movsxd r9, dword [rbx + command-y]
  mov r11d, [rbx + command-length]
  test r11d, r11d
  jnz .text
  mov r10d, [rbx + command-width]
  mov r11d, [rbx + command-height]
  call (fill)
  jmp .next
.text:
  mov rcx, [rdx + area-width]
  lea r10, [rbx + command-width]
  call (glyphs)
.next:
  mov eax, [rbx + command-size]
  add rbx, rax
  jmp .command
.done:
  pop rbx
  ret
end-code

\ Starts a command with the pixel in eax, the place in r8 and r9, and the length of a text in ecx.
\ Returns its address in rdi. When the list is full, this processor draws all of it. In a process,
\ that only has a picture, the rest is lost.
code (new-command)
  mov rdx, area
  mov rdi, [rdx + list-end]
  cmp rdi, [rdx + list-limit]
  jb .room
  cmp qword [rdx + canvas-pixels], 0
  je .room
  push rax
  push rcx
  push r8
  push r9
  push r10
  push r11
  xor r13d, r13d
  mov r14, [rdx + area-height]
  call (paint-rows)
  pop r11
  pop r10
  pop r9
  pop r8
  pop rcx
  pop rax
  mov rdx, area
  mov rdi, [rdx + list-start]
  mov [rdx + list-end], rdi
.room:
  mov [rdi + command-pixel], eax
  mov [rdi + command-length], ecx
  mov [rdi + command-x], r8d
  mov [rdi + command-y], r9d
  ret
end-code
\ Adds the command in rdi to the list, if that is not full. It has rcx bytes after the first parts.
code (add-command)
  mov rdx, area
  cmp rdi, [rdx + list-limit]
  jae .full
  add rcx, 31                            ; with those parts, up to the next cell
  and rcx, -8
  mov [rdi + command-size], ecx
  add rdi, rcx
  mov [rdx + list-end], rdi
.full:
  ret
end-code

\ ---- Drawing

\ Expects a colour in eax and returns the pixel for it there, and the size of the screen in rcx and
\ rdx.
code (to-pixel)
  mov ecx, red-first
  test ecx, ecx
  jz .ordered
  bswap eax
  shr eax, 8
.ordered:
  mov rdx, area
  mov rcx, [rdx + area-width]
  mov rdx, [rdx + area-height]
  ret
end-code
\ Cuts a box in r8 to r11 off at the sides of the screen, whose size is in rcx and rdx. If nothing is left,
\ the width is 0.
code (clip)
  cmp r8, rcx                            ; Sums cannot overflow after these checks.
  jge .none
  cmp r9, rdx
  jge .none
  test r10, r10
  jle .none
  test r11, r11
  jle .none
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
  jle .none
  test r11, r11
  jle .none
  ret
.none:
  xor r10d, r10d
  ret
end-code
\ These two add to the list.
code (box) ( colour x y width height -- )
  dpop r11
  dpop r10
  dpop r9
  dpop r8
  dpop rax
  call (to-pixel)
  call (clip)
  test r10, r10
  jz .done
  xor ecx, ecx
  call (new-command)
  mov [rdi + command-width], r10d
  mov [rdi + command-height], r11d
  mov ecx, 8
  call (add-command)
.done:
  ret
end-code first-only
code (draw-text) ( text length colour x y -- )
  dpop r9
  dpop r8
  dpop rax
  dpop r11
  dpop r10
  call (to-pixel)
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
  sub rcx, r8
  add rcx, 15
  shr rcx, 4
  cmp r11, rcx
  cmovg r11, rcx
  mov ecx, r11d                          ; The text can change before it is drawn, so copy it.
  call (new-command)
  mov rdx, rdi
  add rdi, command-width
  mov rsi, r10
  mov ecx, r11d
  rep movsb
  mov ecx, r11d
  mov rdi, rdx
  call (add-command)
.done:
  ret
end-code first-only

\ ---- The list

\ The longest text goes from one side to the other.
screen-stride 16 / 64 + constant longest-command
: canvas? ( -- flag ) canvas-in-use @ 0<> ;
: use-list ( address bytes -- ) \ from now on. It is empty.
  over area list-start !  over area list-end !  + longest-command - area list-limit ! ;
: clear-list ( -- ) area list-start @ area list-end ! ;
: list-text ( -- address length ) area list-start @  area list-end @ over - ;

code paint-list ( -- ) \ draws what is in the list now
  xor r13d, r13d
  mov rdx, area
  mov r14, [rdx + area-height]
  call (paint-rows)
  mov rdx, area
  mov rax, [rdx + list-start]
  mov [rdx + list-end], rax
  ret
end-code first-only

\ Without a canvas, this sends the list to the driver. In a process, BOX and DRAW-TEXT are then services.
0 value draw-list                        \ kernel/graphics/canvas.fs sets it. The list is empty afterwards.
false value collecting
1600 constant group-bytes                \ With one more command, this still fits in a message.
: drawn ( -- ) collecting if list-text nip group-bytes < if exit then then  draw-list execute ;
: box ( colour x y width height -- ) canvas? if (box) exit then  alone (box) drawn ;
: draw-text ( text length colour x y -- ) canvas? if (draw-text) exit then  alone (draw-text) drawn ;
: pixel ( colour x y -- ) 1 1 box ;
\ A message for each pixel takes long. This runs a word and sends what it draws in groups.
: draw-together ( i*x xt -- j*x )
  canvas? collecting or if execute exit then
  alone clear-list  true to collecting  catch  false to collecting  draw-list execute  throw ;

\ ---- Another scale

framebuffer 28 + l@ constant full-width  framebuffer 32 + l@ constant full-height    \ in pixels of the screen
640 constant least-width  400 constant least-height      \ see boot.h
: scale-fits? ( n -- flag )
  dup 1 = if drop true exit then
  dup 1 full-width 1+ within 0= if drop false exit then
  full-width over / least-width < 0=  full-height rot / least-height < 0= and ;
: canvas-bytes ( scale -- n ) full-width over / swap full-height swap / * 4 * ;
: use-scale { scale -- } \ one that fits
  scale to screen-scale  full-width scale / to screen-width  full-height scale / to screen-height  measure-area ;

run-directly
export box draw-text pixel draw-together canvas? scale-fits?
