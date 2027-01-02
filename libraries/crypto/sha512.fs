\ SHA-512 and SHA-384 (FIPS 180-4), which many certificates use. They work like SHA-256, with numbers of 64 bits, larger blocks and more
\ rounds. SHA-384 begins with other numbers and returns only the first 48 bytes.
\
\   address length result sha512            address length result sha384

128 constant long-block

create state512                          \ from the square roots of the first eight prime numbers
$6a09e667f3bcc908 , $bb67ae8584caa73b , $3c6ef372fe94f82b , $a54ff53a5f1d36f1 ,
$510e527fade682d1 , $9b05688c2b3e6c1f , $1f83d9abfb41bd6b , $5be0cd19137e2179 ,
create state384                          \ from those of the next eight
$cbbb9d5dc1059ed8 , $629a292a367cd507 , $9159015a3070dd17 , $152fecd8f70e5939 ,
$67332667ffc00b31 , $8eb44a8768581511 , $db0c2e0d64f98fa7 , $47b5481dbefa4fa4 ,

create long-round-numbers                \ from the cube roots of the first 80 prime numbers
$428a2f98d728ae22 , $7137449123ef65cd , $b5c0fbcfec4d3b2f , $e9b5dba58189dbbc ,
$3956c25bf348b538 , $59f111f1b605d019 , $923f82a4af194f9b , $ab1c5ed5da6d8118 ,
$d807aa98a3030242 , $12835b0145706fbe , $243185be4ee4b28c , $550c7dc3d5ffb4e2 ,
$72be5d74f27b896f , $80deb1fe3b1696b1 , $9bdc06a725c71235 , $c19bf174cf692694 ,
$e49b69c19ef14ad2 , $efbe4786384f25e3 , $0fc19dc68b8cd5b5 , $240ca1cc77ac9c65 ,
$2de92c6f592b0275 , $4a7484aa6ea6e483 , $5cb0a9dcbd41fbd4 , $76f988da831153b5 ,
$983e5152ee66dfab , $a831c66d2db43210 , $b00327c898fb213f , $bf597fc7beef0ee4 ,
$c6e00bf33da88fc2 , $d5a79147930aa725 , $06ca6351e003826f , $142929670a0e6e70 ,
$27b70a8546d22ffc , $2e1b21385c26c926 , $4d2c6dfc5ac42aed , $53380d139d95b3df ,
$650a73548baf63de , $766a0abb3c77b2a8 , $81c2c92e47edaee6 , $92722c851482353b ,
$a2bfe8a14cf10364 , $a81a664bbc423001 , $c24b8b70d0f89791 , $c76c51a30654be30 ,
$d192e819d6ef5218 , $d69906245565a910 , $f40e35855771202a , $106aa07032bbd1b8 ,
$19a4c116b8d2d0c8 , $1e376c085141ab53 , $2748774cdf8eeb99 , $34b0bcb5e19b48a8 ,
$391c0cb3c5c95a63 , $4ed8aa4ae3418acb , $5b9cca4f7763e373 , $682e6ff3d6b2b8a3 ,
$748f82ee5defb2fc , $78a5636f43172f60 , $84c87814a1f0ab72 , $8cc702081a6439ec ,
$90befffa23631e28 , $a4506cebde82bde9 , $bef9a3f7b2c67915 , $c67178f2e372532b ,
$ca273eceea26619c , $d186b8c721c0c207 , $eada7dd6cde0eb1e , $f57d4f7fee6ed178 ,
$06f067aa72176fba , $0a637dc5a2c898a6 , $113f9804bef90dae , $1b710b35131c471b ,
$28db77f523047d84 , $32caab7b40c72493 , $3c9ebe0a15c9bebc , $431d67c49c100d4c ,
$4cc5d4becb3e42b6 , $597f299cfc657e2a , $5fcb6fab3ad6faec , $6c44198c4a475817 ,
640 allot                                \ the block, extended to 80 numbers

code add-long-blocks ( state address count -- ) \ The same as ADD-BLOCKS, with 64 bits
  mov r12, long-round-numbers
.block:
  mov r13, [rbp + 8]
  xor r14, r14
.load:
  mov rax, [r13 + r14*8]
  bswap rax
  mov [r12 + r14*8 + 640], rax
  inc r14
  cmp r14, 16
  jb .load
.extend:
  mov rax, [r12 + r14*8 + 520]           ; 15 numbers before this one
  mov rcx, rax
  mov rdx, rax
  ror rax, 1
  ror rcx, 8
  shr rdx, 7
  xor rax, rcx
  xor rax, rdx
  mov rbx, [r12 + r14*8 + 624]           ; 2 before
  mov rcx, rbx
  mov rdx, rbx
  ror rbx, 19
  ror rcx, 61
  shr rdx, 6
  xor rbx, rcx
  xor rbx, rdx
  add rax, rbx
  add rax, [r12 + r14*8 + 512]           ; 16 before
  add rax, [r12 + r14*8 + 584]           ; 7 before
  mov [r12 + r14*8 + 640], rax
  inc r14
  cmp r14, 80
  jb .extend
  mov r13, [rbp + 16]
  mov rax, [r13]
  mov rbx, [r13 + 8]
  mov rcx, [r13 + 16]
  mov rdx, [r13 + 24]
  mov rsi, [r13 + 32]
  mov rdi, [r13 + 40]
  mov r8, [r13 + 48]
  mov r9, [r13 + 56]
  xor r14, r14
.round:
  mov r10, rsi
  mov r11, rsi
  ror r10, 14
  ror r11, 18
  xor r10, r11
  ror r11, 23
  xor r10, r11
  add r9, r10
  mov r10, rdi                          ; bits of f where e has a 1, and of g elsewhere
  xor r10, r8
  and r10, rsi
  xor r10, r8
  add r9, r10
  add r9, [r12 + r14*8]
  add r9, [r12 + r14*8 + 640]
  add rdx, r9
  mov r10, rax
  mov r11, rax
  ror r10, 28
  ror r11, 34
  xor r10, r11
  ror r11, 5
  xor r10, r11
  add r9, r10
  mov r10, rax                          ; bits that at least two of a, b and c have
  mov r11, rax
  and r10, rbx
  or r11, rbx
  and r11, rcx
  or r10, r11
  add r10, r9
  mov r9, r8                           ; Each number moves to the next place.
  mov r8, rdi
  mov rdi, rsi
  mov rsi, rdx
  mov rdx, rcx
  mov rcx, rbx
  mov rbx, rax
  mov rax, r10
  inc r14
  cmp r14, 80
  jb .round
  add [r13], rax
  add [r13 + 8], rbx
  add [r13 + 16], rcx
  add [r13 + 24], rdx
  add [r13 + 32], rsi
  add [r13 + 40], rdi
  add [r13 + 48], r8
  add [r13 + 56], r9
  add qword [rbp + 8], 128
  dec qword [rbp]
  jnz .block
  add rbp, 24
  ret
end-code

64 buffer: long-state
long-block 2* buffer: long-rest

: big-endian! ( n address -- ) over 32 rshift over net-l!  4 + net-l! ;

: long-hash { address length result size first | rest blocks -- }
  first long-state 64 move
  length long-block / to blocks  length long-block mod to rest
  blocks if long-state address blocks add-long-blocks then
  long-rest long-block 2* erase
  address length + rest - long-rest rest move  $80 long-rest rest + c!
  rest 112 < if 1 else 2 then to blocks                      \ The length in bits needs 16 bytes at the end.
  length 8 *  long-rest blocks long-block * + 8 - big-endian!
  long-state long-rest blocks add-long-blocks
  long-state 64 bounds do i @ i big-endian! 8 +loop
  long-state result size move ;

: sha512 ( address length result -- ) 64 state512 long-hash ;
: sha384 ( address length result -- ) 48 state384 long-hash ;

\ ---- Signatures name their hash. These words take such a number.

0 enum: with-sha256 with-sha384 with-sha512
64 constant most-digest
: hash-with ( address length result hash -- )
  case with-sha256 of sha256 endof  with-sha384 of sha384 endof  with-sha512 of sha512 endof  true abort" there is no such hash" endcase ;
: hash-bytes ( hash -- n ) case with-sha256 of 32 endof with-sha384 of 48 endof 64 swap endcase ;

export sha512 sha384 with-sha256 with-sha384 with-sha512 hash-with hash-bytes
