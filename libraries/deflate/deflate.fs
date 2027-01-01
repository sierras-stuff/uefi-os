\ Unpacking what was packed with "deflate" (RFC 1951), as in PNG, ZIP and gzip files.
\
\ The packed bits stand either for a byte or for a piece of the last 32 KiB, which is copied. Frequent things have short codes.
\ A table has an entry for every number that the next bits can be, with the meaning of the code that they begin with and its
\ length. So each code takes one look.

\   source length address size inflate     -- how many bytes there are now at ADDRESS

default-words binary-words
part deflate-words

\ ---- Reading bits. Each byte begins with its lowest one.

variable packed                          \ Eight bytes behind the end have to be readable.
variable packed-bits                     \ how many there are
variable packed-place                    \ how many have been read
: bits-here ( -- n ) packed-place @ 8 /mod packed @ + @ swap rshift ;    \ 57 or more
: next-bits { n -- number } \ up to 32
  packed-place @ n + packed-bits @ > damaged-if
  bits-here  1 n lshift 1- and  n packed-place +! ;

\ ---- Tables of codes. An entry has two bytes: the length of the code in the lowest four bits, and above them what it means.
\ 0 stands for bits that no code begins with.

15 constant longest-code
structure
  cell: codes-mask                       \ the bits that are looked up
  2 longest-code lshift bytes: codes-entries
end-structure codes-size
codes-size buffer: letter-codes          \ bytes and lengths of copies
codes-size buffer: distance-codes        \ how far back a copy begins
codes-size buffer: length-codes          \ for the lengths of the other codes
320 buffer: code-lengths                 \ one byte each

code fill-entries ( entry address step count -- ) \ The step is in bytes.
  dpop rcx
  dpop rdx
  dpop rdi
  dpop rax
.entry:
  mov [rdi], ax
  add rdi, rdx
  dec rcx
  jnz .entry
  ret
end-code
: mirrored { number bits | result -- number } \ Codes begin with their highest bit.
  bits 0 ?do result 2* number 1 and or to result  number 2/ to number loop result ;
16 cells buffer: code-counts             \ how many codes have this length
16 cells buffer: code-firsts             \ the next code of this length
: count-lengths { lengths count | longest -- longest }
  code-counts 16 cells erase
  count 0 ?do
    lengths i + c@ dup longest max to longest  cells code-counts + 1 swap +!
  loop  0 code-counts !  longest ;
\ Codes of one length follow each other, and come after the shorter ones.
: number-codes { | first -- }
  16 1 do
    first code-counts i 1- cells + @ + 2* to first  first code-firsts i cells + !
    first code-counts i cells + @ + 1 i lshift > damaged-if
  loop ;
: make-codes { lengths count codes | bits size number -- }
  lengths count count-lengths 1 max to bits  number-codes
  1 bits lshift 1- codes codes-mask !
  codes codes-entries 2 bits lshift erase
  count 0 ?do
    lengths i + c@ to size
    size if
      size cells code-firsts + dup @ to number  1 swap +!
      i 4 lshift size or  number size mirrored 2* codes codes-entries +  2 size lshift  1 bits size - lshift  fill-entries
    then
  loop ;

\ ---- Unpacking

variable unpacked-start  variable unpacked-at  variable unpacked-end    \ Eight bytes behind the end have to be writable.

\ For each length and each distance, a number that begins with the lowest value, and above these 16 bits how many
\ more bits have to be added to it
create copy-lengths
  3 , 4 , 5 , 6 , 7 , 8 , 9 , 10 ,  $1000b , $1000d , $1000f , $10011 ,
  $20013 , $20017 , $2001b , $2001f ,  $30023 , $3002b , $30033 , $3003b ,
  $40043 , $40053 , $40063 , $40073 ,  $50083 , $500a3 , $500c3 , $500e3 ,  258 ,
create copy-distances
  1 , 2 , 3 , 4 ,  $10005 , $10007 , $20009 , $2000d ,  $30011 , $30019 , $40021 , $40031 ,
  $50041 , $50061 , $60081 , $600c1 ,  $70101 , $70181 , $80201 , $80301 ,  $90401 , $90601 , $a0801 , $a0c01 ,
  $b1001 , $b1801 , $c2001 , $c3001 ,  $d4001 , $d6001 ,

0 constant block-ended  1 constant unpacked-full  2 constant bits-wrong
\ One look at the 57 bits from this place on is enough for a length and a distance, which have up to 48.
code unpack-codes ( -- state )
  mov rsi, [packed]
  mov r8, [packed-place]
  mov r9, [packed-bits]
  mov rdi, [unpacked-at]
  mov r10, [unpacked-end]
  mov r11, letter-codes
  mov r13, distance-codes
  mov r12, [r11 + codes-mask]
  mov r14, [r13 + codes-mask]
.code:
  cmp r8, r9
  ja .wrong
  mov rax, r8
  shr rax, 3
  mov rdx, [rsi + rax]
  mov ecx, r8d
  and ecx, 7
  shr rdx, cl
  mov eax, edx
  and eax, r12d
  movzx eax, word [r11 + rax*2 + codes-entries]
  mov ecx, eax
  and ecx, 15
  jz .wrong
  add r8, rcx
  shr rdx, cl
  shr eax, 4
  cmp eax, 256
  jae .copy
  cmp rdi, r10
  jae .full
  mov [rdi], al
  inc rdi
  jmp .code
.copy:
  je .ended
  sub eax, 257
  cmp eax, 29
  jae .wrong
  mov rbx, copy-lengths
  mov ebx, [rbx + rax*8]
  mov ecx, ebx
  shr ecx, 16
  and ebx, $ffff
  mov eax, 1
  shl eax, cl
  dec eax
  and eax, edx
  add ebx, eax                           ; the length
  shr rdx, cl
  add r8, rcx
  mov eax, edx
  and eax, r14d
  movzx eax, word [r13 + rax*2 + codes-entries]
  mov ecx, eax
  and ecx, 15
  jz .wrong
  add r8, rcx
  shr rdx, cl
  shr eax, 4
  cmp eax, 30
  jae .wrong
  mov r15, copy-distances
  mov r15d, [r15 + rax*8]
  mov ecx, r15d
  shr ecx, 16
  and r15d, $ffff
  mov eax, 1
  shl eax, cl
  dec eax
  and eax, edx
  add r15d, eax                          ; the distance
  add r8, rcx
  mov rax, rdi
  sub rax, [unpacked-start]
  cmp r15, rax
  ja .wrong
  mov rax, r10                           ; no more than there is room for
  sub rax, rdi
  jz .full
  cmp rbx, rax
  cmova rbx, rax
  mov rdx, rdi
  sub rdx, r15                           ; from here
  add rbx, rdi                           ; The copy ends here.
  cmp r15d, 8
  jb .bytes
.eight:                                  ; This can go beyond the end of the copy, where nothing is yet.
  mov rax, [rdx]
  mov [rdi], rax
  add rdx, 8
  add rdi, 8
  cmp rdi, rbx
  jb .eight
  mov rdi, rbx
  jmp .code
.bytes:                                  ; The copy can begin with what it has just written.
  mov al, [rdx]
  mov [rdi], al
  inc rdx
  inc rdi
  cmp rdi, rbx
  jb .bytes
  jmp .code
.wrong:
  mov eax, bits-wrong
  jmp .end
.full:
  mov eax, unpacked-full
  jmp .end
.ended:
  xor eax, eax
.end:
  mov [packed-place], r8
  mov [unpacked-at], rdi
  dpush rax
  ret
end-code

: fixed-codes ( -- )
  code-lengths 144 8 fill  code-lengths 144 + 112 9 fill  code-lengths 256 + 24 7 fill  code-lengths 280 + 8 8 fill
  code-lengths 288 letter-codes make-codes
  code-lengths 30 5 fill  code-lengths 30 distance-codes make-codes ;

\ The lengths of the codes are packed with codes, too. The lengths of those come in this order.
create length-order 16 c, 17 c, 18 c, 0 c, 8 c, 7 c, 9 c, 6 c, 10 c, 5 c, 11 c, 4 c, 12 c, 3 c, 13 c, 2 c, 14 c, 1 c, 15 c,
: next-code { codes | entry -- n }
  bits-here codes codes-mask @ and 2* codes codes-entries + w@ to entry
  entry 15 and dup 0= damaged-if  next-bits drop  entry 4 rshift ;
: read-lengths { count | at value again -- } \ The lengths 16, 17 and 18 mean that one is repeated.
  begin at count < while
    length-codes next-code to value  1 to again
    value 16 = if at 0= damaged-if  at 1- code-lengths + c@ to value  2 next-bits 3 + to again else
    value 17 = if 0 to value  3 next-bits 3 + to again else
    value 18 = if 0 to value  7 next-bits 11 + to again then then then
    at again + count > damaged-if
    code-lengths at + again value fill  again +to at
  repeat ;
: own-codes { | letters distances -- }
  5 next-bits 257 + to letters  5 next-bits 1+ to distances  4 next-bits 4 +
  letters 286 > damaged-if
  code-lengths 19 erase
  0 do 3 next-bits  length-order i + c@ code-lengths + c! loop
  code-lengths 19 length-codes make-codes
  letters distances + read-lengths
  code-lengths letters letter-codes make-codes
  code-lengths letters + distances distance-codes make-codes ;

: copy-stored { | length -- state } \ bytes that could not be packed
  packed-place @ 7 + -8 and packed-place !
  16 next-bits to length  16 next-bits length xor $ffff <> damaged-if
  packed-place @ length 8 * + packed-bits @ > damaged-if
  packed-place @ 8 / packed @ +  unpacked-at @  length unpacked-end @ unpacked-at @ - min  move
  length 8 * packed-place +!
  unpacked-at @ length + unpacked-end @ > if unpacked-end @ unpacked-at ! unpacked-full exit then
  length unpacked-at +!  block-ended ;
: unpack-block ( -- state )
  2 next-bits case
    0 of copy-stored endof
    1 of fixed-codes unpack-codes endof
    2 of own-codes unpack-codes endof
    damaged
  endcase ;
: unpack-blocks { | last? state -- }
  begin
    1 next-bits to last?  unpack-block to state
    state bits-wrong = damaged-if
  last? state unpacked-full = or until ;

\ Unpacks up to SIZE bytes. Two bytes come before the bits, which say how they are packed (RFC 1950). If something is wrong, the
\ result is what came before that.
: inflate { source length address size -- n }
  source packed !  length 8 * packed-bits !  0 packed-place !
  address unpacked-start !  address unpacked-at !  address size + unpacked-end !
  length 2 < if 0 exit then
  4 next-bits 8 <> damaged-if  4 next-bits drop  8 next-bits 32 and damaged-if
  ['] unpack-blocks catch refused? drop
  unpacked-at @ address - ;

export inflate
