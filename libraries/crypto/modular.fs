\ Calculating with large numbers modulo another one, for signatures. All of these numbers are public, so the time may depend on them.
\
\ A number is a row of cells with the lowest first. How many there are follows from the modulus, which USE-MODULUS chooses.
\ Divisions would be slow. Therefore (Montgomery) a number x is represented by x * R modulo m, where R is 2 to the power of 64 times the number of
\ cells. A multiplication then also divides by R, which only needs multiplications.

64 constant most-cells                   \ 4096 bits
most-cells 8 * constant most-bytes

structure
  cell: modulus-cells
  cell: modulus-inverse                  \ -1/m modulo 2^64
  most-bytes bytes: modulus-number
  most-bytes bytes: modulus-square       \ R * R modulo m, which converts other numbers
end-structure modulus-size

variable cells-now  variable inverse-now  variable modulus-now
: use-modulus ( modulus -- )
  dup modulus-cells @ cells-now !  dup modulus-inverse @ inverse-now !  modulus-number modulus-now ! ;

most-bytes 16 + buffer: modular-sum

code multiply-modular ( a b result -- ) \ One of the numbers has to be less than m. The result may be in the same place as one of them.
  mov r12, modular-sum
  mov r14, [cells-now]
  xor eax, eax
  xor r8d, r8d
.clear:
  mov [r12 + r8*8], rax
  inc r8
  cmp r8, r14
  jbe .clear
  mov rsi, [rbp + 16]
  mov rbx, [rbp + 8]
  mov r13, [modulus-now]
  mov r11, [inverse-now]
  xor r8d, r8d
.row:
  mov r10, [rbx + r8*8]                  ; adds one cell of b, times a
  xor ecx, ecx
  xor r9d, r9d
.multiply:
  mov rax, [rsi + r9*8]
  mul r10
  add rax, rcx
  adc rdx, 0
  add [r12 + r9*8], rax
  adc rdx, 0
  mov rcx, rdx
  inc r9
  cmp r9, r14
  jb .multiply
  xor edi, edi
  add [r12 + r14*8], rcx
  adc edi, 0
  mov r10, [r12]                         ; adds m so many times that the lowest cell becomes 0, and moves all cells down by one
  imul r10, r11
  mov rax, [r13]
  mul r10
  add rax, [r12]
  adc rdx, 0
  mov rcx, rdx
  mov r9d, 1
.reduce:
  cmp r9, r14
  jae .reduced
  mov rax, [r13 + r9*8]
  mul r10
  add rax, rcx
  adc rdx, 0
  add rax, [r12 + r9*8]
  adc rdx, 0
  mov [r12 + r9*8 - 8], rax
  mov rcx, rdx
  inc r9
  jmp .reduce
.reduced:
  add rcx, [r12 + r14*8]
  adc edi, 0
  mov [r12 + r14*8 - 8], rcx
  mov [r12 + r14*8], rdi
  inc r8
  cmp r8, r14
  jb .row
  mov rdi, [rbp]                         ; The sum is less than 2m.
  mov rcx, r14
  xor r9d, r9d
.subtract:
  mov rax, [r12 + r9*8]
  sbb rax, [r13 + r9*8]
  mov [rdi + r9*8], rax
  inc r9
  dec rcx
  jnz .subtract
  mov rax, [r12 + r14*8]
  sbb rax, 0
  jnc .done
  xor r9d, r9d
.copy:
  mov rax, [r12 + r9*8]
  mov [rdi + r9*8], rax
  inc r9
  cmp r9, r14
  jb .copy
.done:
  add rbp, 24
  ret
end-code

code add-cells ( a b result count -- carry )
  mov rcx, [rbp]
  mov rdi, [rbp + 8]
  mov rsi, [rbp + 16]
  mov rdx, [rbp + 24]
  xor r9d, r9d
.cell:
  mov rax, [rdx + r9*8]
  adc rax, [rsi + r9*8]
  mov [rdi + r9*8], rax
  inc r9
  dec rcx
  jnz .cell
  sbb rax, rax
  add rbp, 24
  mov [rbp], rax
  ret
end-code

code subtract-cells ( a b result count -- borrow )
  mov rcx, [rbp]
  mov rdi, [rbp + 8]
  mov rsi, [rbp + 16]
  mov rdx, [rbp + 24]
  xor r9d, r9d
.cell:
  mov rax, [rdx + r9*8]
  sbb rax, [rsi + r9*8]
  mov [rdi + r9*8], rax
  inc r9
  dec rcx
  jnz .cell
  sbb rax, rax
  add rbp, 24
  mov [rbp], rax
  ret
end-code

most-bytes buffer: no-result
: less? ( a b -- flag ) no-result cells-now @ subtract-cells ;
: in-range? ( a -- flag ) modulus-now @ less? ;
: take-modulus ( a -- ) modulus-now @ over cells-now @ subtract-cells drop ;
: add-modular { a b result -- } a b result cells-now @ add-cells  result in-range? 0= or if result take-modulus then ;
: subtract-modular { a b result -- }
  a b result cells-now @ subtract-cells if result modulus-now @ result cells-now @ add-cells drop then ;

: number-bytes ( -- n ) cells-now @ 8 * ;
: copy-number ( from to -- ) number-bytes move ;
: clear-number ( a -- ) number-bytes erase ;
: same-number? ( a b -- flag ) number-bytes same-bytes? ;
: zero? { a -- flag } 0 cells-now @ 0 do a i 8 * + @ or loop 0= ;

\ Outside, the highest byte comes first. The flag is false if the number needs more cells.
: bytes>number { address length number -- flag }
  number clear-number
  begin length number-bytes > while
    address c@ if false exit then  1 +to address  -1 +to length
  repeat
  length 0 ?do address length + 1- i - c@  number i + c! loop  true ;
: number>bytes { number address length -- } length 0 ?do number i + c@  address length + 1- i - c! loop ;

create one-cells 1 , most-bytes 8 - allot  one-cells 8 + most-bytes 8 - erase
: convert ( a modulus result -- ) >r modulus-square r> multiply-modular ;
: convert-back ( a result -- ) one-cells swap multiply-modular ;

: find-inverse ( n -- n ) \ Each step doubles the number of bits that are right.
  { n } 1  6 0 do dup n * 2 swap - * loop  negate ;

\ The modulus is chosen afterwards, too. The flag is false if it is not odd, or too long.
: new-modulus { address length modulus | square -- flag }
  begin length 0> if address c@ 0= else false then while 1 +to address -1 +to length repeat
  length 1 < length most-bytes > or if false exit then
  address length + 1- c@ 1 and 0= if false exit then
  length 7 + 8 / modulus modulus-cells !
  modulus use-modulus  address length modulus modulus-number bytes>number drop
  modulus modulus-number @ find-inverse modulus modulus-inverse !  modulus use-modulus
  modulus modulus-square to square
  \ 1, or 0 if m is 1, is doubled until it is R * R.
  square clear-number  1 square !  square in-range? 0= if false exit then
  number-bytes 16 * 0 do square square square add-modular loop  true ;

most-bytes buffer: power-base
: power-modular { base exponent count result | started -- } \ The exponent has COUNT cells and is not 0. BASE is converted.
  base power-base copy-number  false to started
  count 64 * 0 do
    started if result result result multiply-modular then
    exponent count 64 * 1- i - 64 /mod 8 * swap >r + @ r> rshift 1 and if
      started if result power-base result multiply-modular else power-base result copy-number true to started then
    then
  loop ;
