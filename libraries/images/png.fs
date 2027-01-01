\ PNG files (www.w3.org/TR/png). The rows are packed, and each was changed by a filter before that, so that similar rows
\ and pixels become small numbers.

\ ---- Undoing the filters. What is left of a pixel, above it, and to the left above it is there already.

code add-above ( row above count -- )
  dpop rcx
  dpop rsi
  dpop rdi
  test rcx, rcx
  jle .end
.byte:
  mov al, [rsi]
  add [rdi], al
  inc rsi
  inc rdi
  dec rcx
  jnz .byte
.end:
  ret
end-code
code add-left ( address step count -- ) \ The first address has something at its left.
  dpop rcx
  dpop rdx
  dpop rdi
  mov rsi, rdi
  sub rsi, rdx
  test rcx, rcx
  jle .end
.byte:
  mov al, [rsi]
  add [rdi], al
  inc rsi
  inc rdi
  dec rcx
  jnz .byte
.end:
  ret
end-code
code add-average ( address above step count -- )
  dpop rcx
  dpop rdx
  dpop rsi
  dpop rdi
  mov r8, rdi
  sub r8, rdx
  test rcx, rcx
  jle .end
.byte:
  movzx eax, byte [rsi]
  movzx edx, byte [r8]
  add eax, edx
  shr eax, 1
  add [rdi], al
  inc rsi
  inc rdi
  inc r8
  dec rcx
  jnz .byte
.end:
  ret
end-code
\ Adds the one of the three that is nearest to left + above - corner.
code add-nearest ( address above step count -- )
  dpop r9
  dpop rdx
  dpop rsi
  dpop rdi
  mov r8, rdi
  sub r8, rdx                            ; left
  mov r10, rsi
  sub r10, rdx                           ; the corner
  test r9, r9
  jle .end
.byte:
  movzx eax, byte [r8]
  movzx ebx, byte [rsi]
  movzx ecx, byte [r10]
  mov r11d, ebx
  sub r11d, ecx                          ; how far left is from the sum
  mov r12d, eax
  sub r12d, ecx                          ; how far above is from it
  lea r13d, [r11 + r12]                  ; and the corner
  mov edx, r11d
  neg edx
  cmovns r11d, edx
  mov edx, r12d
  neg edx
  cmovns r12d, edx
  mov edx, r13d
  neg edx
  cmovns r13d, edx
  cmp r12d, r11d                         ; The first of equal ones counts.
  cmovl eax, ebx
  cmovl r11d, r12d
  cmp r13d, r11d
  cmovl eax, ecx
  add [rdi], al
  inc rdi
  inc rsi
  inc r8
  inc r10
  dec r9
  jnz .byte
.end:
  ret
end-code

: add-half-above { row above count -- } count 0 ?do row i + dup c@ above i + c@ 2/ + swap c! loop ;
\ The first pixel of a row has nothing at its left, which counts as 0.
: undo-filter { row above step count filter | rest -- }
  step count min to step  count step - to rest
  filter case
    0 of endof
    1 of row step + step rest add-left endof
    2 of row above count add-above endof
    3 of row above step add-half-above  row step + above step + step rest add-average endof
    4 of row above step add-above  row step + above step + step rest add-nearest endof
    damaged
  endcase ;

\ ---- The parts of the file

0 value png-bits                         \ per number
0 value png-kind                         \ whether there are colours, a table of them, and opacity
0 value png-packed  0 value png-packed-length    \ the packed rows, which can be in several parts
0 value png-colours                      \ how many the table has
create png-table 256 cells allot         \ the colours, and above each of them how opaque it is
: png-parts ( -- n ) \ numbers per pixel
  png-kind case 0 of 1 endof  2 of 3 endof  3 of 1 endof  4 of 2 endof  6 of 4 endof  damaged endcase ;
: check-png-bits ( -- )
  png-bits dup 1 = over 2 = or over 4 = or swap 8 = or  png-kind 0= png-kind 3 = or and
  png-bits 8 = or  png-bits 16 = png-kind 3 <> and or  0= damaged-if ;
: png-step ( -- n ) png-bits png-parts * 7 + 8 / ;       \ bytes from one pixel to the next, for filters
: png-row-bytes ( width -- n ) png-bits png-parts * * 7 + 8 / ;

: set-png-parts ( -- ) \ of 16 bits, only the upper 8 count
  png-bits 8 / { bytes }
  png-kind case
    0 of 0 0 0 -1 endof
    2 of 0 bytes bytes 2* -1 endof
    4 of 0 0 0 bytes endof
    6 of 0 bytes bytes 2* bytes 3 * endof
    3 of 0 0 0 -1 endof                  \ These are places in the table.
    damaged
  endcase  bytes png-parts * parts-at ;
: table-chunk { at length -- }
  length 3 / 256 min to png-colours
  png-colours 0 ?do
    at i 3 * + 3 at-file dup c@ 16 lshift over 1+ c@ 8 lshift or swap 2 + c@ or  $ff000000 or  png-table i cells + !
  loop ;
: key-chunk { at length | parts -- } \ the colour that stands for the background
  png-parts to parts  length parts 2* < damaged-if
  png-bits 8 < if
    at large16 255 and  dup 1 png-bits lshift < if 0 0 rot set-colour else drop then exit
  then
  0 key !
  parts 0 do
    at i 2* + large16  png-bits 8 = if 255 and i 8 * else dup 8 rshift swap 255 and 8 lshift or i 16 * then
    lshift key +!
  loop
  1 parts png-bits * lshift 1- key-mask ! ;
: opaque-chunk { at length -- }
  png-kind 3 = if
    length 256 min 0 ?do
      png-table i cells + dup @ $ffffff and  at i + small8 24 lshift or  swap !
    loop
  else png-kind 0= png-kind 2 = or if at length key-chunk then then ;
: packed-chunk { at length -- }
  at length at-file  png-packed png-packed-length + length move  length +to png-packed-length ;
: name4 ( text length -- n ) drop net-l@ ;
: take-chunk { name at length -- }
  name s" PLTE" name4 = if at length table-chunk exit then
  name s" tRNS" name4 = if at length opaque-chunk exit then
  name s" IDAT" name4 = if at length packed-chunk then ;
: take-chunks { at | length name -- } \ up to the end, or as far as the file goes
  begin at 8 in-file? while
    at large32 to length  at 4 + large32 to name  8 +to at
    name s" IEND" name4 = if exit then
    at length in-file? 0= if at left-after to length then
    name at length take-chunk
    at length + 4 + to at                \ a checksum
  repeat ;

\ ---- The rows

0 value png-rows                         \ where the unpacked ones are
0 value png-zeros                        \ a row of zeros, which is above the first one
: png-row>pixels { row address count -- }
  png-bits 8 <  png-kind 3 = or if row address count png-bits numbers>pixels
  else row address count parts>pixels then ;
\ An image can come in seven passes, of which each has more of the pixels, so that the first ones show it roughly.
\ A pass has a first pixel, and steps.
create png-passes
  0 c, 0 c, 8 c, 8 c,  4 c, 0 c, 8 c, 8 c,  0 c, 4 c, 4 c, 8 c,  2 c, 0 c, 4 c, 4 c,
  0 c, 2 c, 2 c, 4 c,  1 c, 0 c, 2 c, 2 c,  0 c, 1 c, 1 c, 2 c,
create png-whole 0 c, 0 c, 1 c, 1 c,
: pass-size { pass -- width height }
  pixels-wide pass c@ - pass 2 + c@ + 1- 0 max pass 2 + c@ /
  pixels-high pass 1+ c@ - pass 3 + c@ + 1- 0 max pass 3 + c@ /
  2dup 0= swap 0= or if 2drop 0 0 then ;
: pass-bytes ( pass -- n ) pass-size swap png-row-bytes 1+ * ;
: pass>pixels { pass rows end | width height bytes above -- rows } \ Each row begins with the number of its filter.
  pass pass-size to height to width  width png-row-bytes to bytes  png-zeros to above
  pass 2 + c@ 4 * pixel-step !
  height 0 ?do
    rows bytes + 1+ end > if true to image-damaged? leave then
    rows 1+ above png-step bytes rows c@ undo-filter
    rows 1+ to above
    above  i pass 3 + c@ * pass 1+ c@ + pixel-row pass c@ 4 * +  width png-row>pixels
    rows bytes + 1+ to rows
  loop rows ;
: passes ( interlaced? -- last first ) if png-passes 28 bounds else png-whole 4 bounds then ;
: unpack-rows { interlaced? | size -- n }
  0 interlaced? passes do i pass-bytes + 4 +loop to size
  size pages-free 4096 * > no-memory-if
  size 16 + work to png-rows
  png-packed png-packed-length png-rows size inflate ;
: png-rows>pixels { interlaced? | end -- }
  interlaced? unpack-rows png-rows + to end
  pixels-wide png-row-bytes 8 + clean-work to png-zeros
  png-rows interlaced? passes do i swap end pass>pixels 4 +loop drop  4 pixel-step ! ;

: decode-png { | width height interlaced? -- }
  16 large32 to width  20 large32 to height
  24 small8 to png-bits  25 small8 to png-kind  28 small8 to interlaced?
  interlaced? 1 > 26 large16 0<> or damaged-if  check-png-bits
  set-png-parts  0 to png-colours  png-table 256 cells erase
  png-kind 0= png-bits 8 < and if png-bits fill-greys then
  file-length 16 + clean-work to png-packed  0 to png-packed-length
  33 take-chunks
  png-kind 3 = if
    256 0 do png-table i cells + @ dup $ffffff and swap 24 rshift i set-colour loop
  then
  png-packed-length 0= damaged-if
  width height start-pixels  interlaced? png-rows>pixels ;
