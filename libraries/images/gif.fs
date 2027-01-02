\ GIF files (www.w3.org/Graphics/GIF/spec-gif89a.txt). A file has one picture or several, which are shown one after the other. Each
\ covers only a part of the image, and is a list of numbers of colours, packed with LZW.

\ ---- Unpacking. Each code stands for a text, and every code after the first one also adds another: the last text and the byte that follows
\ it. That has just been written, so an entry of the table only needs the place and the length there.

4096 constant most-strings
most-strings 8 * buffer: strings         \ for each code the place in the result and the length, four bytes each
most-strings 64 + constant string-room   \ how far the last text can go beyond the end
variable string-base                     \ where the result begins
variable clear-code                      \ the one that empties the table. The next one ends the picture
variable first-width                     \ the bits of a code when the table is empty

\ Stops at the end of the packed bytes, at a code that makes no sense, or when there are ROOM bytes.
code unpack-strings ( packed length address room bits -- count )
  dpop rcx
  dpop r11
  dpop rdi
  dpop r10
  dpop rsi
  add r10, rsi
  add r11, rdi
  mov [string-base], rdi
  mov eax, 1
  shl eax, cl
  mov [clear-code], rax
  inc ecx
  mov [first-width], rcx
  xor r8d, r8d                           ; the bits that are not used yet
  xor r9d, r9d                           ; and how many there are
.clear:
  mov rbx, [clear-code]
  add rbx, 2                             ; the next code that gets a text
  mov r12, [first-width]
  xor r13d, r13d                         ; the length of the last text, which begins at r14
.code:
  cmp r9, r12
  jae .have
  cmp rsi, r10
  jae .end
  movzx eax, byte [rsi]
  inc rsi
  mov ecx, r9d
  shl rax, cl
  or r8, rax
  add r9, 8
  jmp .code
.have:
  mov ecx, r12d
  mov eax, 1
  shl eax, cl
  dec eax
  and rax, r8
  shr r8, cl
  sub r9, r12
  mov rdx, [clear-code]
  cmp rax, rdx
  je .clear
  inc rdx
  cmp rax, rdx
  je .end
  test r13, r13
  jz .added
  cmp rbx, most-strings                  ; A full table stays as it is.
  jae .added
  mov rdx, strings
  mov [rdx + rbx*8], r14d
  lea ecx, [r13 + 1]
  mov [rdx + rbx*8 + 4], ecx
  inc rbx
  cmp r12, 12
  jae .added
  mov edx, 1
  mov ecx, r12d
  shl edx, cl
  cmp rbx, rdx
  jb .added
  inc r12
.added:
  mov r14, rdi
  sub r14, [string-base]
  cmp rax, [clear-code]
  jae .string
  mov [rdi], al
  inc rdi
  mov r13d, 1
  jmp .next
.string:
  cmp rax, rbx
  jae .end
  mov rdx, strings
  mov r13d, [rdx + rax*8 + 4]
  mov edx, [rdx + rax*8]
  add rdx, [string-base]
  mov ecx, r13d
.copy:
  mov al, [rdx]                          ; The last byte can be the first one of this text.
  mov [rdi], al
  inc rdx
  inc rdi
  dec ecx
  jnz .copy
.next:
  cmp rdi, r11
  jb .code
.end:
  mov rax, rdi
  sub rax, [string-base]
  dpush rax
  ret
end-code

code place-numbers ( source address count hidden -- ) \ with the table COLOURS. The number HIDDEN changes nothing.
  dpop r8
  dpop rcx
  dpop rdi
  dpop rsi
  mov r9, colours
.pixel:
  movzx eax, byte [rsi]
  cmp eax, r8d
  je .next
  mov eax, [r9 + rax*4]
  mov [rdi], eax
.next:
  inc rsi
  add rdi, 4
  dec rcx
  jnz .pixel
  ret
end-code

\ ---- The parts of the file

0 value gif-at                           \ the next part
0 value gif-colours  0 value gif-colours-at      \ the table for all pictures
0 value gif-plays                        \ how often all of them are shown, or 0 for no end
\ The picture that comes next
0 value gif-left  0 value gif-top  0 value gif-wide  0 value gif-high  false value gif-mixed?     \ whether its rows are in another order
0 value gif-table  0 value gif-table-at
-1 value gif-hidden                      \ the number that lets one see what is behind, or -1
0 value gif-after                        \ what happens to the picture before the next one, see below
0 value gif-ms                           \ how long it is shown
2 constant gif-erases  3 constant gif-restores   \ The background, or what was there before, comes back. Otherwise the picture stays.

: gif? ( -- flag ) 0 13 in-file? if 0 large32 $47494638 =  4 small16 dup $6137 = swap $6139 = or and else false then ;
: table-colours ( flags -- n ) dup 128 and if 7 and 2 swap lshift else drop 0 then ;
: read-gif-header ( -- )
  10 small8 table-colours to gif-colours  13 to gif-colours-at  gif-colours 3 * 13 + to gif-at  1 to gif-plays ;
\ Data come in pieces with up to 255 bytes. The length is in front of each, and 0 ends them, as does the end of the file.
: piece-length ( -- n ) gif-at 1 in-file? if gif-at small8 else 0 then ;
: skip-pieces ( -- ) begin piece-length dup 1+ +to gif-at 0= until ;

100 constant usual-ms
: read-control { | flags -- }
  piece-length 4 < damaged-if  gif-at 1+ small8 to flags
  flags 2 rshift 7 and to gif-after
  \ Pictures without a time, or with a very short one, are shown as long as in other programs.
  gif-at 2 + small16 10 * dup 20 < if drop usual-ms then to gif-ms
  flags 1 and if gif-at 4 + small8 else -1 then to gif-hidden ;
: repeats? ( -- flag ) \ whether this part says how often
  piece-length 11 = gif-at 16 in-file? and if
    gif-at 1+ 11 at-file 11 s" NETSCAPE2.0" text=  gif-at 12 + small8 3 = and  gif-at 13 + small8 1 = and else false then ;
: read-extension ( -- )
  gif-at 1+ small8  2 +to gif-at
  case
    $f9 of read-control endof
    $ff of repeats? if gif-at 14 + small16 dup if 1+ then to gif-plays then endof
  endcase skip-pieces ;
: read-picture { | flags -- } \ GIF-AT is then behind its table.
  gif-at 1+ small16 to gif-left  gif-at 3 + small16 to gif-top
  gif-at 5 + small16 to gif-wide  gif-at 7 + small16 to gif-high
  gif-at 9 + small8 to flags  10 +to gif-at  flags 64 and 0<> to gif-mixed?
  flags table-colours to gif-table  gif-at to gif-table-at  gif-table 3 * +to gif-at
  gif-table 0= if gif-colours to gif-table  gif-colours-at to gif-table-at then ;
: next-picture? ( -- flag ) \ false after the last one
  -1 to gif-hidden  0 to gif-after  usual-ms to gif-ms
  begin gif-at 1 in-file? while
    gif-at small8 case
      $21 of read-extension endof
      $2c of read-picture true exit endof
      0 of 1 +to gif-at endof            \ Some programs write one too many.
      drop false exit
    endcase
  repeat false ;
: skip-picture ( -- ) 1 +to gif-at skip-pieces ;

\ ---- Drawing the picture, over what PIXELS has already

: read-gif-table { | at -- }
  colours 256 4 * erase  gif-table-at gif-table 3 * at-file to at
  gif-table 0 ?do
    at c@ 16 lshift at 1+ c@ 8 lshift or at 2 + c@ or colour>pixel  colours i 4 * + l!  3 +to at
  loop ;
: gather-pieces { | packed length part -- packed length }
  file-length gif-at - 1 max work to packed
  begin piece-length dup while
    gif-at 1+ left-after min to part
    gif-at 1+ part at-file  packed length +  part move  part +to length
    gif-at small8 1+ +to gif-at
  repeat drop  1 +to gif-at  packed length ;
\ Rows in another order: every eighth one first, then those in the middle, and so on.
: mixed-row { n high -- y }
  n high 7 + 8 / < if n 8 * exit then  high 7 + 8 / negate +to n
  n high 3 + 8 / < if n 8 * 4 + exit then  high 3 + 8 / negate +to n
  n high 1+ 4 / < if n 4 * 2 + exit then  high 1+ 4 / negate +to n
  n 2* 1+ ;
: draw-row { numbers count n | y -- } \ COUNT is how many of the picture there are.
  gif-mixed? if n gif-high mixed-row else n then gif-top + to y
  count n gif-wide * -  gif-wide min  pixels-wide gif-left - min to count
  y pixels-high <  count 0> and if numbers n gif-wide * +  y pixel-row gif-left 4 * +  count gif-hidden place-numbers then ;
: draw-picture { | bits numbers count -- }
  gif-at small8 to bits  1 +to gif-at  bits 2 9 within 0= damaged-if
  read-gif-table
  gif-wide gif-high * string-room + work to numbers
  gather-pieces numbers gif-wide gif-high * bits unpack-strings  gif-wide gif-high * min to count
  count gif-wide gif-high * < if true to image-damaged? then
  gif-high 0 ?do numbers count i draw-row loop ;

: decode-gif ( -- ) \ the first picture
  read-gif-header  6 small16 8 small16 start-pixels  next-picture? 0= damaged-if  draw-picture ;
