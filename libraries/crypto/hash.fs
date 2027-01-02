\ SHA-256 (FIPS 180-4): a number of 32 bytes that identifies a text of any length. Nobody knows how to find two texts with the same one.
\
\   address length result sha256                    -- of one text
\   hash start-hash                                 -- or of a text in several pieces. HASH has HASH-SIZE bytes
\   address length hash add-to-hash
\   hash result finish-hash                         -- changes nothing in HASH, so more pieces can follow

32 constant digest-size
64 constant hash-block                   \ A text is processed in blocks of this size.

structure
  32 bytes: hash-state                   \ eight numbers of four bytes
  cell: hash-length                      \ how many bytes have been added
  hash-block bytes: hash-rest            \ the beginning of a block that is not full yet
end-structure hash-size

: l, ( n -- ) here l! 4 allot ;

create first-state                       \ from the square roots of the first eight prime numbers
$6a09e667 l, $bb67ae85 l, $3c6ef372 l, $a54ff53a l, $510e527f l, $9b05688c l, $1f83d9ab l, $5be0cd19 l,

create round-numbers                     \ from the cube roots of the first 64 prime numbers
$428a2f98 l, $71374491 l, $b5c0fbcf l, $e9b5dba5 l, $3956c25b l, $59f111f1 l, $923f82a4 l, $ab1c5ed5 l,
$d807aa98 l, $12835b01 l, $243185be l, $550c7dc3 l, $72be5d74 l, $80deb1fe l, $9bdc06a7 l, $c19bf174 l,
$e49b69c1 l, $efbe4786 l, $0fc19dc6 l, $240ca1cc l, $2de92c6f l, $4a7484aa l, $5cb0a9dc l, $76f988da l,
$983e5152 l, $a831c66d l, $b00327c8 l, $bf597fc7 l, $c6e00bf3 l, $d5a79147 l, $06ca6351 l, $14292967 l,
$27b70a85 l, $2e1b2138 l, $4d2c6dfc l, $53380d13 l, $650a7354 l, $766a0abb l, $81c2c92e l, $92722c85 l,
$a2bfe8a1 l, $a81a664b l, $c24b8b70 l, $c76c51a3 l, $d192e819 l, $d6990624 l, $f40e3585 l, $106aa070 l,
$19a4c116 l, $1e376c08 l, $2748774c l, $34b0bcb5 l, $391c0cb3 l, $4ed8aa4a l, $5b9cca4f l, $682e6ff3 l,
$748f82ee l, $78a5636f l, $84c87814 l, $8cc70208 l, $90befffa l, $a4506ceb l, $bef9a3f7 l, $c67178f2 l,
256 allot                                \ the block, extended to 64 numbers

\ ---- One block after the other. In the standard, eax, ebx, ecx, edx, esi, edi, r8d and r9d are called a to h.

code add-blocks ( state address count -- ) \ The count must not be 0.
  mov r12, round-numbers
.block:
  mov r13, [rbp + 8]
  xor r14d, r14d
.load:
  mov eax, [r13 + r14*4]
  bswap eax
  mov [r12 + r14*4 + 256], eax
  inc r14d
  cmp r14d, 16
  jb .load
.extend:
  mov eax, [r12 + r14*4 + 196]           ; 15 numbers before this one
  mov ecx, eax
  mov edx, eax
  ror eax, 7
  ror ecx, 18
  shr edx, 3
  xor eax, ecx
  xor eax, edx
  mov ebx, [r12 + r14*4 + 248]           ; 2 before
  mov ecx, ebx
  mov edx, ebx
  ror ebx, 17
  ror ecx, 19
  shr edx, 10
  xor ebx, ecx
  xor ebx, edx
  add eax, ebx
  add eax, [r12 + r14*4 + 192]           ; 16 before
  add eax, [r12 + r14*4 + 228]           ; 7 before
  mov [r12 + r14*4 + 256], eax
  inc r14d
  cmp r14d, 64
  jb .extend
  mov r13, [rbp + 16]
  mov eax, [r13]
  mov ebx, [r13 + 4]
  mov ecx, [r13 + 8]
  mov edx, [r13 + 12]
  mov esi, [r13 + 16]
  mov edi, [r13 + 20]
  mov r8d, [r13 + 24]
  mov r9d, [r13 + 28]
  xor r14d, r14d
.round:
  mov r10d, esi
  mov r11d, esi
  ror r10d, 6
  ror r11d, 11
  xor r10d, r11d
  ror r11d, 14
  xor r10d, r11d
  add r9d, r10d
  mov r10d, edi                          ; bits of f where e has a 1, and of g elsewhere
  xor r10d, r8d
  and r10d, esi
  xor r10d, r8d
  add r9d, r10d
  add r9d, [r12 + r14*4]
  add r9d, [r12 + r14*4 + 256]
  add edx, r9d
  mov r10d, eax
  mov r11d, eax
  ror r10d, 2
  ror r11d, 13
  xor r10d, r11d
  ror r11d, 9
  xor r10d, r11d
  add r9d, r10d
  mov r10d, eax                          ; bits that at least two of a, b and c have
  mov r11d, eax
  and r10d, ebx
  or r11d, ebx
  and r11d, ecx
  or r10d, r11d
  add r10d, r9d
  mov r9d, r8d                           ; Each number moves to the next place.
  mov r8d, edi
  mov edi, esi
  mov esi, edx
  mov edx, ecx
  mov ecx, ebx
  mov ebx, eax
  mov eax, r10d
  inc r14d
  cmp r14d, 64
  jb .round
  add [r13], eax
  add [r13 + 4], ebx
  add [r13 + 8], ecx
  add [r13 + 12], edx
  add [r13 + 16], esi
  add [r13 + 20], edi
  add [r13 + 24], r8d
  add [r13 + 28], r9d
  add qword [rbp + 8], 64
  dec qword [rbp]
  jnz .block
  add rbp, 24
  ret
end-code

\ ---- Texts of any length

: start-hash ( hash -- ) first-state over hash-state 32 move  0 swap hash-length ! ;

: add-to-hash { address length hash | used part -- }
  hash hash-length @ hash-block mod to used
  length hash hash-length +!
  used if
    hash-block used - length min to part
    address hash hash-rest used + part move
    address part + to address  length part - to length
    used part + hash-block < if exit then
    hash hash-state hash hash-rest 1 add-blocks
  then
  length hash-block / to part
  part if hash hash-state address part add-blocks then
  address part hash-block * +  hash hash-rest  length hash-block mod  move ;

hash-size buffer: last-hash
create hash-end $80 c, 63 allot          \ A 1 as the first bit after the text, and then zeros

\ The text ends with its length in bits, in the last eight bytes of a block.
: finish-hash { hash result | bits -- }
  hash last-hash hash-size move
  last-hash hash-length @ 8 * to bits
  hash-end  119 last-hash hash-length @ hash-block mod - hash-block mod 1+  last-hash add-to-hash
  bits 32 rshift last-hash hash-rest 56 + net-l!  bits last-hash hash-rest 60 + net-l!
  last-hash hash-state last-hash hash-rest 1 add-blocks
  8 0 do last-hash hash-state i 4 * + l@  result i 4 * + net-l! loop ;

hash-size buffer: only-hash
: sha256 ( address length result -- )
  only-hash start-hash  -rot only-hash add-to-hash  only-hash swap finish-hash ;

export sha256 start-hash add-to-hash finish-hash hash-size digest-size
