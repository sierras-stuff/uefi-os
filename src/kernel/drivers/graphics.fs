\ Drawing in pixels. Colours are $rrggbb. Whatever falls outside the screen is left out.
\
\ BOX and DRAW-TEXT draw straight to the screen, or on a canvas in memory that SHOW copies there,
\ which avoids flicker. For the canvas they only add to a list. SHOW then divides the rows of the
\ screen between all processors that have nothing else to do. Each draws the part of the list that
\ is in its rows, and copies the pixels that changed. This is machine code, because it handles
\ every pixel.
\
\ On a screen with small pixels, SCREEN-SCALE is more than 1. The canvas has the size that programs see, and
\ SHOW enlarges it. So only the words that write to the screen know about this.

\ What the machine code needs to know. The first two groups of three have the same parts.
structure
  cell: area-pixels                      \ of the screen
  cell: area-row                         \ bytes from one row to the next, with padding
  cell: canvas-pixels                    \ of the canvas, whose rows have no padding
  cell: canvas-row
  cell: area-width
  cell: area-height
  cell: shown-pixels                     \ what SHOW last put on the screen
  cell: show-all                         \ whether the screen may differ from that
  cell: list-start                       \ what has yet to be drawn on the canvas
  cell: list-end
  cell: list-limit                       \ from here on, there may be no room for another text
  cell: skip-from                        \ rows that SHOW-ROWS leaves out, because the mouse
  cell: skip-to                          \ pointer is there
  cell: next-row                         \ the first that no processor has taken
  cell: rows-done
  cell: area-scale                       \ how many pixels of the screen are one here, in both directions
  cell: area-drawing                     \ how many processors are in DRAW-STRIPS
  cell: area-step                        \ bytes on the screen for a row of the canvas
end-structure area-size
area-size buffer: area
area area-size erase
screen area area-pixels !  screen-stride 4 * area area-row !
: measure-area ( -- ) \ after a change of the scale, too
  screen-width 4 *  area canvas-row !
  screen-width      area area-width !   screen-height area area-height !
  screen-height     area next-row !
  screen-scale      area area-scale !   screen-stride screen-scale * 4 * area area-step ! ;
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

\ In the picture of a window, a command can also be an image: pixels that the process has in its memory. ADD-PICTURE
\ copies them, so there are none in the list of the canvas.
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
\ which has no canvas, the rest is lost.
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
\ Returns what (FILL) and (GLYPHS) need for the whole screen.
code (screen)
  mov rdx, area
  mov rdi, [rdx + area-pixels]
  mov rsi, [rdx + area-row]
  mov rcx, [rdx + area-width]
  xor r13d, r13d
  mov r14, [rdx + area-height]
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
\ Draws such a box straight on the screen, with its pixels enlarged.
code (screen-box)
  call (screen)
  mov rdx, area
  mov rcx, [rdx + area-scale]
  imul r8, rcx
  imul r9, rcx
  imul r10, rcx
  imul r11, rcx
  imul r14, rcx
  call (fill)
  ret
end-code
\ The same for a text, as (GLYPHS) gets it. There is a small box for each pixel of a character. This is not
\ fast, but almost everything is drawn on the canvas.
code (enlarged-glyphs)
  push rax
  push r11
  push r10
  push r9
  push r8
.character:
  xor ecx, ecx                           ; Bits 0 to 2 are the column, and 3 to 5 the row.
.bit:
  mov r10, [rsp + 16]
  movzx eax, byte [r10]
  sub eax, 32
  cmp eax, 95
  jb .printable
  mov eax, 31                            ; a question mark
.printable:
  mov rdx, glyphs
  mov rax, [rdx + rax*8]
  shr rax, cl
  and eax, 1
  jz .next
  push rcx
  mov r8, rcx
  and r8, 7
  shl r8, 1
  add r8, [rsp + 8]
  mov r9, rcx
  shr r9, 3
  shl r9, 1
  add r9, [rsp + 16]
  mov r10d, 2
  mov r11d, 2
  mov rdx, area
  mov rcx, [rdx + area-width]
  mov rdx, [rdx + area-height]
  call (clip)
  test r10, r10
  jz .drawn
  mov rax, [rsp + 40]
  call (screen-box)
.drawn:
  pop rcx
.next:
  inc rcx
  cmp rcx, 64
  jb .bit
  add qword [rsp], 16
  inc qword [rsp + 16]
  dec qword [rsp + 24]
  jnz .character
  add rsp, 40
  ret
end-code

code box ( colour x y width height -- )
  dpop r11
  dpop r10
  dpop r9
  dpop r8
  dpop rax
  call (to-pixel)
  call (clip)
  test r10, r10
  jz .done
  mov rcx, canvas-in-use
  cmp qword [rcx], 0
  jne .canvas
  call (screen-box)
.done:
  ret
.canvas:
  xor ecx, ecx
  call (new-command)
  mov [rdi + command-width], r10d
  mov [rdi + command-height], r11d
  mov ecx, 8
  call (add-command)
  ret
end-code first-only
: pixel ( colour x y -- ) 1 1 box ;

code draw-text ( text length colour x y -- )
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
  mov rcx, canvas-in-use
  cmp qword [rcx], 0
  jne .canvas
  mov rdx, area
  cmp qword [rdx + area-scale], 1
  jne .enlarged
  call (screen)
  call (glyphs)
.done:
  ret
.enlarged:
  call (enlarged-glyphs)
  ret
.canvas:                                 ; The text can change before SHOW, so copy it.
  mov ecx, r11d
  call (new-command)
  mov rdx, rdi
  add rdi, command-width
  mov rsi, r10
  mov ecx, r11d
  rep movsb
  mov ecx, r11d
  mov rdi, rdx
  call (add-command)
  ret
end-code first-only

\ ---- The canvas

\ The longest text goes from one side to the other.
screen-stride 16 / 64 + constant longest-command
: canvas? ( -- flag ) canvas-in-use @ 0<> ;
: make-list ( -- )
  list-bytes 4096 / pages { start }
  start 0= abort" there is no memory for a canvas"
  start area list-start !  start area list-end !
  start list-bytes + longest-command - area list-limit ! ;
: canvas-pages ( width height -- n ) * 4 * 4095 + 4096 / ;
: use-canvas { start n -- } \ N pages for the canvas, and as many for what is shown
  start area canvas-pixels !  start n 4096 * + area shown-pixels ! ;
: make-canvas { | n start -- }
  screen-width screen-height canvas-pages to n
  area list-start @ 0= if make-list then
  screen if n 2* pages to start then
  start 0= abort" there is no screen, or no memory for a canvas"
  start n use-canvas ;
: canvas ( flag -- )
  alone
  dup area canvas-pixels @ 0= and if make-canvas then
  >bool canvas-in-use !  true area show-all ! ;      \ Text may have changed the screen.

\ Writes the pixel in eax for column rcx in a row that begins at r10, enlarged by the number in rsi.
code (enlarge)
  push rbx
  push rcx
  mov rdx, area
  mov rdx, [rdx + area-row]
  mov rdi, rcx
  imul rdi, rsi
  lea rdi, [r10 + rdi*4]
  mov rbx, rsi
.row:
  mov rcx, rsi
.pixel:
  mov [rdi + rcx*4 - 4], eax
  dec rcx
  jnz .pixel
  add rdi, rdx
  dec rbx
  jnz .row
  pop rcx
  pop rbx
  mov rdx, area
  ret
end-code

\ Shows the rows from r13 up to r14. Screen memory is slow, so this writes only the pixels that
\ changed. Usually these are few, so what takes the time is finding them. That is why it compares
\ eight at once.
code (show-rows)
  push rbx
  mov rdx, area
  mov r8, r13
  imul r8, [rdx + canvas-row]
  mov r9, r8
  mov r10, r13
  imul r10, [rdx + area-step]
  mov rsi, [rdx + area-scale]
  add r8, [rdx + canvas-pixels]
  add r9, [rdx + shown-pixels]
  add r10, [rdx + area-pixels]
  mov r11, r13                           ; the row, and from here on the width in r13
  mov r13, [rdx + area-width]
  jmp .check
.row:
  cmp r11, [rdx + skip-from]
  jl .wanted
  cmp r11, [rdx + skip-to]
  jl .row_done
.wanted:
  xor ecx, ecx                           ; the pixel in this row
  cmp qword [rdx + show-all], 0
  jne .copy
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
  cmp rsi, 1
  jne .large
  mov [r10 + rcx*4], eax
.same:
  inc rcx
  cmp rcx, rbx
  jb .pixel
  cmp rcx, r13
  jb .next
.row_done:
  mov rdx, area
  add r8, [rdx + canvas-row]
  add r9, [rdx + canvas-row]
  add r10, [rdx + area-step]
  inc r11
.check:
  cmp r11, r14
  jl .row
  pop rbx
  ret
.large:
  call (enlarge)
  jmp .same
.copy:                                   ; all of the row
  mov eax, [r8 + rcx*4]
  mov [r9 + rcx*4], eax
  cmp rsi, 1
  jne .large_copy
  mov [r10 + rcx*4], eax
.copied:
  inc rcx
  cmp rcx, r13
  jb .copy
  jmp .row_done
.large_copy:
  call (enlarge)
  jmp .copied
end-code
code show-rows ( from to -- )
  dpop r14
  dpop r13
  call (show-rows)
  ret
end-code

\ Every processor runs this for a frame, and takes one strip of rows after another. So one that
\ comes late, or not at all, has no strip that the others wait for. When NEXT-ROW is not below the
\ height, there is nothing to do.
48 constant strip-rows
code draw-strips ( -- )
  mov rdx, area
  lock add qword [rdx + area-drawing], 1
.strip:
  mov rdx, area
  mov r13d, strip-rows
  lock xadd [rdx + next-row], r13        ; takes them in one step
  cmp r13, [rdx + area-height]
  jae .done
  lea r14, [r13 + strip-rows]
  cmp r14, [rdx + area-height]
  cmovg r14, [rdx + area-height]
  push r13
  push r14
  call (paint-rows)
  call (show-rows)
  pop r14
  pop r13
  sub r14, r13
  mov rdx, area
  lock add [rdx + rows-done], r14
  jmp .strip
.done:
  mov rdx, area
  lock sub qword [rdx + area-drawing], 1
  ret
end-code
\ Before the size of the canvas changes: there are no more rows to take, and nobody is still looking.
code stop-strips ( -- )
  mov rdx, area
  mov eax, $40000000
  lock xadd [rdx + next-row], eax
.wait:
  pause
  cmp qword [rdx + area-drawing], 0
  jne .wait
  ret
end-code first-only
code wait-for-rows ( -- ) \ of the other processors
  mov rdx, area
  mov rax, [rdx + area-height]
.wait:
  cmp [rdx + rows-done], rax
  jge .done
  pause
  jmp .wait
.done:
  ret
end-code
: draw-all ( -- ) \ and empty the list
  0 area rows-done !  0 area next-row !  \ in this order, as a late processor may be looking
  ['] draw-strips ask-for-help  draw-strips  wait-for-rows
  area list-start @ area list-end ! ;

\ ---- Another scale. What has been drawn in this frame is lost, so the next one has to follow soon.

framebuffer 28 + l@ constant full-width  framebuffer 32 + l@ constant full-height    \ in pixels of the screen
640 constant least-width  400 constant least-height      \ see boot.h
: scale-fits? ( n -- flag )
  dup 1 = if drop true exit then
  dup 1 full-width 1+ within 0= if drop false exit then
  full-width over / least-width < 0=  full-height rot / least-height < 0= and ;
: change-scale ( n -- )
  undisturbed { scale | n before old start -- }
  area canvas-pixels @ to old
  screen-width screen-height canvas-pages to before
  full-width scale / full-height scale / canvas-pages to n
  old if n 2* pages dup 0= abort" there is no memory for a canvas of that size" to start then
  stop-strips
  scale to screen-scale  full-width scale / to screen-width  full-height scale / to screen-height
  measure-area  true area show-all !
  old if start n use-canvas  area list-start @ area list-end !  old before 2* free-pages then
  scale set-console-scale ;

\ ---- Pictures. A process can have a list of its own, which it fills without the kernel. That is the
\ picture of its window. The kernel copies it, checks it, and adds it to the list of the canvas.

$10000 constant picture-bytes            \ at most
: begin-picture ( address -- ) \ in the process. The address has as many bytes
  dup area list-start !  dup area list-end !
  picture-bytes + longest-command 2* - area list-limit !
  0 area canvas-pixels !  true canvas-in-use ! ;
: picture-ends ( -- address address ) area list-start area list-end ;    \ where these two are
: clear-picture ( -- ) area list-start @ area list-end ! ;

\ Texts may be anywhere, as (GLYPHS) checks each pixel. (FILL) relies on BOX for that. The numbers
\ have no sign here, so negative ones are too large.
: valid-command? { command left | size length -- flag }
  left command-bytes < if false exit then
  command command-size l@ to size  command command-length l@ to length
  size command-bytes <  size left > or  size 7 and or if false exit then
  length image-length = if
    size image-bytes <> if false exit then  0 to length  \ The rest is as for a box.
  then
  length if length command-width size > 0= exit then     \ the text and what is before it
  command command-x l@ command command-width l@ + screen-width > 0=
  command command-y l@ command command-height l@ + screen-height > 0= and ;
: valid-picture? { address length | at -- flag }
  begin at length < while
    address at + length at - valid-command? 0= if false exit then
    address at + command-size l@ +to at
  repeat true ;

\ The rectangle of a picture is that of the first box in it.
: picture-rect ( address length -- x y width height )
  0= if drop 200 200 480 120 exit then
  { first }
  first command-length l@ if 0 0 0 0 exit then
  first command-x l@  first command-y l@  first command-width l@  first command-height l@ ;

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
: add-commands { address length -- }
  area list-end @ length + area list-limit @ > if paint-list then
  address area list-end @ length move  length area list-end +! ;

\ ---- Images. Everything before one has to be on the canvas already, so the first processor draws that alone.

: canvas-place ( x y -- address ) screen-width * + 4 * area canvas-pixels @ + ;
\ If the process does not have the memory any more, the image is left out. That can happen to a window that is late,
\ as its last picture stays.
: copy-image { command process -- }
  paint-list
  command image-source @  command image-row @
  command command-x l@ command command-y l@ canvas-place  area canvas-row @
  command command-width l@ 4 *  command command-height l@  process copy-rows drop ;
: add-picture ( address length process -- ) \ one that is valid
  alone { address length process | at from }
  begin at length < while
    address at +  dup command-length l@ image-length = if
      address from + at from - add-commands  dup process copy-image
      command-size l@ +to at  at to from
    else command-size l@ +to at then
  repeat
  address from + at from - add-commands ;

: colour>pixel ( colour -- pixel ) \ as images have them
  red-first if dup 16 rshift  over $ff00 and or  swap 255 and 16 lshift or then ;
: copy-to-canvas { source row x y width height -- }
  paint-list
  height 0 ?do  source i row * +  x y i + canvas-place  width 4 * move  loop ;
: add-image { source row x y width height | new -- }
  area list-end @ to new
  new area list-limit @ u< 0= if exit then
  image-bytes new command-size l!  0 new command-pixel l!  image-length new command-length l!
  x new command-x l!  y new command-y l!  width new command-width l!  height new command-height l!
  source new image-source !  row new image-row !  image-bytes area list-end +! ;
\ ROW is the number of pixels from the beginning of one row to that of the next.
: draw-image { source row x y width height -- }
  canvas? 0= abort" an image needs a window"
  row 4 * to row
  x 0< if x 4 * negate +to source  x +to width  0 to x then
  y 0< if y negate row * +to source  y +to height  0 to y then
  screen-width x - width min to width  screen-height y - height min to height
  width 0> height 0> and 0= if exit then
  source row x y width height
  area canvas-pixels @ if copy-to-canvas else add-image then ;    \ In a process, there is only the picture.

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

: on-screen ( row -- row ) 0 max screen-height min ;
: pointer-rows ( y -- from to )
  dup on-screen  swap pointer-pixels pointer-width / + on-screen ;

\ The pointer changes the canvas, so its rows have to wait until everything is drawn.
: show ( -- ) \ the canvas, with the mouse pointer on top
  undisturbed
  canvas? 0= if exit then
  mouse drop { x y }
  y pointer-rows area skip-to ! area skip-from !
  draw-all
  0 area skip-from !  0 area skip-to !
  x y ['] cover at-pointer  y pointer-rows show-rows  x y ['] uncover at-pointer
  false area show-all ! ;

run-directly
export box draw-text pixel draw-image colour>pixel canvas? canvas show scale-fits?
export picture-bytes begin-picture clear-picture picture-ends picture-rect valid-picture? add-picture
