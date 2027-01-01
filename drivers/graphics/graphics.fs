\ The driver of the screen. Only this server and the console of the kernel write to screen memory, which the firmware
\ has set up. Whoever draws shares a canvas with the server. For each frame, it compares the canvas with
\ what is on the screen, and copies the pixels that have changed. It adds the mouse pointer, and enlarges each
\ pixel if SCREEN-SCALE is more than 1. Before that, it draws on the canvas what is in a list, which is shared, too.

default-words system-words internals driver-words internals
part graphics-words

\ What the machine code needs to know
structure
  cell: screen-pixels
  cell: screen-row                       \ bytes from one row to the next, with padding
  cell: screen-step                      \ bytes for a row of the canvas
  cell: shown-scale                      \ how many pixels of the screen are one of the canvas, in both directions
  cell: shown-pixels                     \ what is on the screen, as on a canvas
  cell: show-all                         \ whether the screen may differ from that
  cell: from-pixels                      \ the canvas, whose rows have no padding
  cell: from-row
  cell: from-width
  cell: skip-from                        \ rows that SHOW-ROWS leaves out, because the mouse
  cell: skip-to                          \ pointer is there
  cell: next-row                         \ the first that nobody has taken
  cell: rows-done
end-structure output-size
output-size buffer: output
output output-size erase
screen output screen-pixels !  screen-stride 4 * output screen-row !

\ Writes the pixel in eax for column rcx in a row that begins at r10, enlarged by the number in rsi.
code (enlarge)
  push rbx
  push rcx
  mov rdx, output
  mov rdx, [rdx + screen-row]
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
  mov rdx, output
  ret
end-code

\ Shows the rows from r13 up to r14. Screen memory is slow, so this writes only the pixels that
\ changed. Usually these are few, so what takes the time is finding them. That is why it compares
\ eight at once.
code (show-rows)
  push rbx
  mov rdx, output
  mov r8, r13
  imul r8, [rdx + from-row]
  mov r9, r8
  mov r10, r13
  imul r10, [rdx + screen-step]
  mov rsi, [rdx + shown-scale]
  add r8, [rdx + from-pixels]
  add r9, [rdx + shown-pixels]
  add r10, [rdx + screen-pixels]
  mov r11, r13                           ; the row, and from here on the width in r13
  mov r13, [rdx + from-width]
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
  mov rdx, output
  add r8, [rdx + from-row]
  add r9, [rdx + from-row]
  add r10, [rdx + screen-step]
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

\ The server and its helpers run this for a frame, and take one strip of rows after another. So one that
\ comes late, or not at all, has no strip that the others wait for. When NEXT-ROW is not below the height, there is
\ nothing to do. A strip is small enough to stay in the cache between drawing and showing it.
48 constant strip-rows
code draw-strips ( -- )
.strip:
  mov rcx, area
  mov rdx, output
  mov r13d, strip-rows
  lock xadd [rdx + next-row], r13        ; takes them in one step
  cmp r13, [rcx + area-height]
  jae .done
  lea r14, [r13 + strip-rows]
  cmp r14, [rcx + area-height]
  cmovg r14, [rcx + area-height]
  push r13
  push r14
  call (paint-rows)
  call (show-rows)
  pop r14
  pop r13
  sub r14, r13
  mov rdx, output
  lock add [rdx + rows-done], r14
  jmp .strip
.done:
  ret
end-code
code wait-for-rows ( -- ) \ of the helpers
  mov rdx, output
  mov rax, area
  mov rax, [rax + area-height]
.wait:
  cmp [rdx + rows-done], rax
  jge .done
  pause
  jmp .wait
.done:
  ret
end-code
code show-rows ( from to -- )
  dpop r14
  dpop r13
  call (show-rows)
  ret
end-code
run-directly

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

\ ---- A frame

$40000000 constant no-rows               \ more than any screen has
no-rows output next-row !
5 value most-helping                     \ To wake more takes longer than the time that they save.
: free-helper? { n | memory -- flag } \ Nobody takes the results of the last frame, as there are none.
  n processor processor-memory @ to memory
  memory memory-work @ if false exit then  0 memory memory-word !  true ;
: ask-to-draw ( -- )
  processor-total most-helping 1+ min 1 ?do
    i free-helper? if 0 ['] draw-strips i run-on then
  loop ;
: draw-rows ( -- )
  0 output rows-done !  0 output next-row !        \ in this order, as a late helper may be looking
  use-table ask-to-draw  draw-strips  wait-for-rows  no-rows output next-row ! ;
\ The pointer is on the canvas only while its rows are copied.
: show-frame { x y -- }
  y pointer-rows output skip-to ! output skip-from !
  draw-rows
  0 output skip-from !  0 output skip-to !
  x y ['] cover at-pointer  y pointer-rows show-rows  x y ['] uncover at-pointer ;
: take-scale ( scale -- )
  dup scale-fits? 0= abort" that scale does not fit the screen"
  dup output shown-scale @ = if drop exit then
  dup use-scale  dup output shown-scale !  screen-stride * 4 * output screen-step !  true output show-all ! ;
: use-commands { list length -- } \ The kernel has checked those of windows.
  list area list-start !  list length + area list-end ! ;
\ Each question costs a system call, so this asks only about memory that the last frame did not have.
0 value asker                            \ whose message this is
0 value known-canvas  0 value known-bytes  0 value known-list  0 value known-asker
: shared-with-us? { canvas bytes list -- flag }
  canvas known-canvas =  bytes known-bytes = and  list known-list = and  asker known-asker = and if true exit then
  canvas bytes shared-by-sender?  list list-bytes shared-by-sender? and 0= if false exit then
  canvas to known-canvas  bytes to known-bytes  list to known-list  asker to known-asker  true ;
: show-canvas { canvas scale x y all? list length -- code }
  scale take-scale  all? if true output show-all ! then
  canvas scale canvas-bytes list shared-with-us? 0= if unshared-canvas exit then
  list length use-commands
  canvas area canvas-pixels !  canvas output from-pixels !
  area canvas-row @ output from-row !  screen-width output from-width !
  x y show-frame  false output show-all !  0 ;

\ ---- Drawing without a canvas. On an enlarged screen, a text consists of a box for each pixel of its characters.
\ This is not fast, but almost everything is drawn on a canvas.

code enlarged-box ( pixel x y width height -- )
  dpop r11
  dpop r10
  dpop r9
  dpop r8
  dpop rax
  mov rdx, area
  mov rcx, [rdx + area-width]
  mov rdx, [rdx + area-height]
  call (clip)
  test r10, r10
  jz .done
  mov rdx, output
  mov rcx, [rdx + shown-scale]
  imul r8, rcx
  imul r9, rcx
  imul r10, rcx
  imul r11, rcx
  mov rdi, [rdx + screen-pixels]
  mov rsi, [rdx + screen-row]
  xor r13d, r13d
  mov r14, full-height
  call (fill)
.done:
  ret
end-code
run-directly
: glyph ( char -- address ) 32 - dup 95 u< 0= if drop 31 then 8 * glyphs + ;     \ 31 is a question mark.
: enlarged-char { char pixel x y -- }
  8 0 do  char glyph i + c@  8 0 do
    dup i rshift 1 and if pixel  x i 2* +  y j 2* +  2 2 enlarged-box then
  loop drop loop ;
: signed-l@ ( address -- n ) l@ dup $80000000 and if $ffffffff00000000 or then ;
: enlarged-command { command | x y length -- }
  command command-x signed-l@ to x  command command-y signed-l@ to y  command command-length l@ to length
  length 0= if
    command command-pixel l@ x y command command-width l@ command command-height l@ enlarged-box exit
  then
  length 0 do  command command-width i + c@  command command-pixel l@  x i 16 * +  y  enlarged-char loop ;
: draw-enlarged { list length | at -- }
  begin at length < while  list at + enlarged-command  list at + command-size l@ +to at  repeat ;
: draw-commands { list length scale -- code }
  scale take-scale
  scale 1 > if list length draw-enlarged 0 exit then
  screen area canvas-pixels !  output screen-row @ area canvas-row !
  list length use-commands  paint-list  measure-area  0 ;

\ ---- The server. Only the kernel and the process of the desktop may draw.

: graphics-reply ( text length code -- text length code )
  -rot begin-request  message-sender to asker
  asker may-draw? 0= abort" this process cannot use the screen"
  case
    graphics-show of 0 number 1 number 2 number 3 number 4 number 5 number 6 number show-canvas endof
    graphics-draw of 1 data-after 0 number draw-commands endof
    true abort" the driver of the screen does not know this request"
  endcase
  no-text ;
: run-graphics ( -- )
  1 canvas-bytes 4095 + 4096 / pages dup 0= abort" there is not enough memory" output shown-pixels !
  ['] graphics-reply serve-messages ;

export run-graphics
