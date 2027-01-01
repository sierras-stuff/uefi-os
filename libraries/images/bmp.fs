\ BMP files, and the images in ICO files, which are the same without the first 14 bytes. Rows begin at a multiple of four
\ bytes, and the last row comes first, unless the height is negative.

0 value bmp-header                       \ where the second header is, and its size
0 value bmp-header-size
0 value bmp-data                         \ where the pixels are
0 value bmp-wide  0 value bmp-high  false value bmp-downwards?
0 value bmp-bits  0 value bmp-packing    \ the bits of a pixel, and how they are packed
0 value bmp-colours                      \ how many colours the table has, and where it is
0 value bmp-table  0 value bmp-table-step
false value bmp-opaque?                  \ whether the highest of four bytes says how opaque a pixel is, as in icons
0 constant not-packed  1 constant packed-bytes  2 constant packed-halves  3 constant with-masks  6 constant with-four-masks
: bmp-field ( n -- offset ) bmp-header + ;

: old-header ( -- ) \ with 12 bytes
  4 bmp-field small16 to bmp-wide  6 bmp-field small16 to bmp-high  false to bmp-downwards?
  10 bmp-field small16 to bmp-bits  not-packed to bmp-packing  0 to bmp-colours  3 to bmp-table-step ;
: new-header ( -- )
  4 bmp-field signed32 to bmp-wide
  8 bmp-field signed32 dup 0< to bmp-downwards?  abs to bmp-high
  14 bmp-field small16 to bmp-bits  16 bmp-field small32 to bmp-packing
  32 bmp-field small32 to bmp-colours  4 to bmp-table-step ;
: read-bmp-header { at -- }
  at to bmp-header  at small32 to bmp-header-size
  bmp-header-size 12 = if old-header else
    bmp-header-size 40 < damaged-if  new-header
  then
  bmp-header bmp-header-size + to bmp-table
  \ The masks are a part of the larger headers.
  bmp-header-size 40 = if
    bmp-packing with-masks = if 12 +to bmp-table then  bmp-packing with-four-masks = if 16 +to bmp-table then
  then
  bmp-bits 8 > 0= if
    1 bmp-bits lshift  bmp-colours 0= if dup to bmp-colours then  bmp-colours min to bmp-colours
  then ;
: bmp-row-bytes ( -- n ) bmp-wide bmp-bits * 31 + 32 / 4 * ;
: bmp-row ( n -- address ) bmp-downwards? 0= if bmp-high 1- swap - then pixel-row ;

: read-bmp-table ( -- ) \ blue, green, red
  256 0 do 0 255 i set-colour loop
  bmp-colours 256 min 0 ?do
    bmp-table i bmp-table-step * + 3 at-file  dup w@ swap 2 + c@ 16 lshift or  255 i set-colour
  loop ;

\ ---- Masks say which bits belong to red, green, blue, and how opaque a pixel is. Three of eight bits are parts like any
\ others. Else each pixel becomes four bytes first.

structure
  cell: mask-bits
  cell: mask-shift
  cell: mask-most                        \ the highest number, or 0 without such a part
end-structure mask-size
4 mask-size * buffer: masks
: nth-mask ( n -- mask ) mask-size * masks + ;
: lowest-bit { n | count -- count } n if begin n 1 and 0= while n 2/ to n  1 +to count repeat then count ;
: set-mask { bits n | mask -- }
  n nth-mask to mask
  bits mask mask-bits !  bits lowest-bit mask mask-shift !  bits mask mask-shift @ rshift mask mask-most ! ;
: read-masks ( -- )
  bmp-packing with-masks = bmp-packing with-four-masks = or if
    3 0 do 40 i 4 * + bmp-field small32 i set-mask loop
    bmp-packing with-four-masks =  bmp-header-size 56 < 0= or if 52 bmp-field small32 else 0 then 3 set-mask exit
  then
  bmp-bits 16 = if $7c00 0 set-mask $3e0 1 set-mask $1f 2 set-mask else
    $ff0000 0 set-mask $ff00 1 set-mask $ff 2 set-mask
  then bmp-opaque? if $ff000000 else 0 then 3 set-mask ;
code masked>bytes ( source address count size masks -- ) \ The numbers have 2 or 4 bytes.
  dpop r11
  dpop r8
  dpop r9
  dpop rdi
  dpop rsi
.pixel:
  mov r10d, [rsi]
  cmp r8, 2
  jne .whole
  movzx r10d, r10w
.whole:
  xor ebx, ebx
.part:
  imul r12d, ebx, mask-size
  add r12, r11
  mov eax, 255
  mov r13, [r12 + mask-most]
  test r13, r13
  jz .store
  mov eax, r10d
  and rax, [r12 + mask-bits]
  mov rcx, [r12 + mask-shift]
  shr rax, cl
  imul rax, rax, 255
  xor edx, edx
  div r13
.store:
  mov [rdi + rbx], al
  inc ebx
  cmp ebx, 4
  jne .part
  add rsi, r8
  add rdi, 4
  dec r9
  jnz .pixel
  ret
end-code

\ ---- Packed rows of 8 or 4 bits. Two bytes are a count and what to repeat, and a count of 0 begins something else.
\ They become one byte for each pixel.

0 value packed-at                        \ in the file
: packed-pair ( -- first second ) packed-at small8  packed-at 1+ small8  2 +to packed-at ;
: place-number { number x y address -- }
  x bmp-wide <  y bmp-high < and if number  y bmp-wide * x + address +  c! then ;
: half { byte n -- number } n 1 and if byte 15 and else byte 4 rshift then ;
: unpack-bmp { address | x y halves? count value -- }
  bmp-packing packed-halves = to halves?  bmp-data to packed-at
  begin packed-at 2 in-file?  y bmp-high < and while
    packed-pair to value to count
    count if
      count 0 do  halves? if value i half else value then  x y address place-number  1 +to x  loop
    else value case
      0 of 0 to x  1 +to y endof
      1 of exit endof
      2 of packed-pair +to y +to x endof
      to count
      packed-at  halves? if count 1+ 2/ else count then  in-file? 0= damaged-if
      count 0 do
        halves? if packed-at i 2/ + small8 i half else packed-at i + small8 then  x y address place-number  1 +to x
      loop
      halves? if count 1+ 2/ else count then 1+ -2 and +to packed-at  0
    endcase then
  repeat ;
: packed-bmp>pixels { | numbers -- }
  bmp-wide bmp-high * clean-work to numbers
  ['] unpack-bmp numbers swap catch refused? if drop true to image-damaged? then
  bmp-high 0 do numbers i bmp-wide * +  i bmp-row  bmp-wide 8 numbers>pixels loop ;

\ ---- Rows that are not packed

0 value row-work                         \ for pixels with masks
: bmp-row>pixels { row address -- }
  bmp-bits 8 > 0= if row address bmp-wide bmp-bits numbers>pixels exit then
  bmp-bits 24 = if row address bmp-wide parts>pixels exit then
  row row-work bmp-wide bmp-bits 8 / masks masked>bytes  row-work address bmp-wide parts>pixels ;
: plain-bmp>pixels { | bytes row -- }
  bmp-row-bytes to bytes  bytes 8 + work to row
  bmp-bits 24 = if 2 1 0 -1 3 else
    bmp-wide 4 * 8 + work to row-work  0 1 2  3 nth-mask mask-most @ if 3 else -1 then 4
  then parts-at
  bmp-high 0 do
    bmp-data i bytes * + bytes in-file? 0= if true to image-damaged? leave then
    \ A copy, as bytes behind the last pixel are read, too
    bmp-data i bytes * + bytes at-file row bytes move  row i bmp-row bmp-row>pixels
  loop ;
: check-bmp ( -- )
  bmp-wide 1 <  bmp-high 1 < or damaged-if
  bmp-bits dup 1 = over 2 = or over 4 = or over 8 = or over 16 = or over 24 = or swap 32 = or 0= damaged-if
  bmp-packing case
    not-packed of false endof
    packed-bytes of bmp-bits 8 <> endof
    packed-halves of bmp-bits 4 <> endof
    with-masks of bmp-bits 16 < endof
    with-four-masks of bmp-bits 16 < endof
    s" this kind of BMP file is not supported" refuse
  endcase damaged-if ;
: bmp>pixels ( -- ) \ BMP-DATA is set.
  check-bmp  read-bmp-table  read-masks
  bmp-wide bmp-high start-pixels
  bmp-packing packed-bytes =  bmp-packing packed-halves = or if packed-bmp>pixels else plain-bmp>pixels then ;
: decode-bmp ( -- ) false to bmp-opaque?  14 read-bmp-header  10 small32 to bmp-data  bmp>pixels ;
