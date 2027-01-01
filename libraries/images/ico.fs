\ ICO files contain the same icon in several sizes, each as a PNG file or as a BMP file without its first header. The largest
\ one is used, and of those the one with the most colours.

: icon-entry ( n -- offset ) 16 * 6 + ;
: icon-side ( offset -- n ) small8 dup 0= if drop 256 then ;
: icon-value { n | at -- value } \ A higher one is better.
  n icon-entry to at  at icon-side at 1+ icon-side * 256 *  at 6 + small16 255 min + ;
: best-icon { | best value -- n }
  -1 to value
  4 small16 0 ?do i icon-value dup value > if to value i to best else drop then loop
  value 0< damaged-if  best ;

\ After the rows comes one bit for each pixel, which is 1 where the background is visible.
code hide-pixels ( bits address count pixel -- )
  dpop rdx
  dpop rcx
  dpop rdi
  dpop rsi
  xor eax, eax
.pixel:
  mov r8d, eax
  shr r8d, 3
  movzx r8d, byte [rsi + r8]
  mov r9d, eax
  not r9d
  and r9d, 7                             ; The highest bit is the first one.
  bt r8d, r9d
  jnc .next
  mov [rdi + rax*4], edx
.next:
  inc rax
  cmp rax, rcx
  jb .pixel
  ret
end-code
: hide-with-bits { | at bytes -- }
  bmp-data bmp-row-bytes bmp-high * + to at  bmp-wide 31 + 32 / 4 * to bytes
  bmp-high 0 do
    at i bytes * + bytes in-file? 0= if leave then
    at i bytes * + bytes at-file  i bmp-row  bmp-wide back-pixel hide-pixels
  loop ;
\ Pixels of 32 bits say how opaque they are, if that is not 0 for all.
: any-opaque? { | at -- flag }
  bmp-wide bmp-high * 0 ?do
    bmp-data i 4 * + 3 + to at  at 1 in-file? 0= if false unloop exit then
    at small8 if true unloop exit then
  loop false ;
: decode-icon-bmp ( -- )
  0 read-bmp-header  bmp-high 2/ to bmp-high
  bmp-table bmp-bits 8 > if 0 else bmp-colours bmp-table-step * then + to bmp-data
  check-bmp  bmp-bits 32 = if any-opaque? else false then to bmp-opaque?
  bmp>pixels  bmp-opaque? 0= if hide-with-bits then ;
