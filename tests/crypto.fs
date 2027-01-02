\ The library for cryptography. The expected results are those of the standards, or were calculated with Python.
new
include libraries/crypto/main.fs
default-words
look-inside crypto-words internals

64 buffer: answer
: digit ( n -- char ) dup 10 < if [char] 0 else 87 then + ;
: is-hex? { text length | good -- flag } \ whether ANSWER begins with these bytes
  true to good
  length 0 do
    answer i 2/ + c@  i 1 and if 15 and else 4 rshift then digit  text i + c@ <> if false to good then
  loop good ;
: hashed ( text length -- ) answer sha256 ;

\ Hashes of no text, of a short one, and of lengths around the end of a block
create ramp 256 allot
: fill-ramp ( -- ) 256 0 do i ramp i + c! loop ;
fill-ramp
T{ ramp 0 hashed s" e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855" is-hex? -> true }T
T{ s" abc" hashed s" ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad" is-hex? -> true }T
T{ ramp 55 hashed s" 463eb28e72f82e0a96c0a4cc53690c571281131f672aa229e0d45ae59b598b59" is-hex? -> true }T
T{ ramp 56 hashed s" da2ae4d6b36748f2a318f23e7ab1dfdf45acdc9d049bd80e59de82a60895f562" is-hex? -> true }T
T{ ramp 63 hashed s" 29af2686fd53374a36b0846694cc342177e428d1647515f078784d69cdb9e488" is-hex? -> true }T
T{ ramp 64 hashed s" fdeab9acf3710362bd2658cdc9a29e8f9c757fcf9811603a8c447cd1d9151108" is-hex? -> true }T
T{ ramp 65 hashed s" 4bfd2c8b6f1eec7a2afeb48b934ee4b2694182027e6d0fc075074f2fabb31781" is-hex? -> true }T
T{ ramp 119 hashed s" da18797ed7c3a777f0847f429724a2d8cd5138e6ed2895c3fa1a6d39d18f7ec6" is-hex? -> true }T
T{ ramp 120 hashed s" f52b23db1fbb6ded89ef42a23ce0c8922c45f25c50b568a93bf1c075420bbb7c" is-hex? -> true }T
T{ ramp 200 hashed s" 1901da1c9f699b48f6b2636e65cbf73abf99d0441ef67f5c540a42f7051dec6f" is-hex? -> true }T

\ A million letters, in pieces of 1000
1000 buffer: letters  letters 1000 char a fill
hash-size buffer: pieces
: million ( -- ) pieces start-hash  1000 0 do letters 1000 pieces add-to-hash loop  pieces answer finish-hash ;
T{ million s" cdc76e5c9914fb9281a1c7e284d73e67f1809a48a497200e046d39ccc7112cd0" is-hex? -> true }T

\ Pieces of every size give the same hash as the whole. Reading the result changes nothing.
: in-pieces { size | at -- }
  pieces start-hash  0 to at
  begin at 200 < while
    ramp at + size 200 at - min pieces add-to-hash  at size + to at  pieces answer finish-hash
  repeat ;
: wrong-sizes ( -- n ) 0 130 1 do
  i in-pieces s" 1901da1c9f699b48f6b2636e65cbf73abf99d0441ef67f5c540a42f7051dec6f" is-hex? 0= if 1+ then loop ;
T{ wrong-sizes -> 0 }T

\ HMAC, with keys that are shorter than a block, as long as one, and longer (RFC 4231 has the first)
: signed ( text length key length -- ) start-hmac add-to-hmac answer finish-hmac ;
T{ s" what do ya want for nothing?" s" Jefe" signed s" 5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843" is-hex? -> true }T
T{ s" abc" ramp 64 signed s" 6ab541b4869dca71c4ca11d8bb1b02533b789a557583161429292c7404bc21f6" is-hex? -> true }T
T{ s" abc" ramp 65 signed s" dfbffee4671bad00ed5d1e1999d55ed3b0cc774ac357f9ebf649c1612414fcec" is-hex? -> true }T
T{ s" abc" ramp 131 signed s" f6419d49f0166fe606006d0c34822b29e624c1f5dfff8a27d0eed3a71c9cc82a" is-hex? -> true }T

\ HKDF: the first and the third example of RFC 5869
22 buffer: secret  secret 22 11 fill
digest-size buffer: made-key
: show-key ( -- ) made-key answer digest-size move ;
T{ ramp 13 secret 22 made-key extract-key show-key s" 077709362c2e32df0ddc3f0dc47bba6390b6c73bb50f9c3122ec844ad7c2b3e5" is-hex? -> true }T
made-key ramp 240 + 10 answer 42 expand-key
T{ s" 3cb25f25faacd57a90434f64d0362f2a2d2d0a90cf1a5a4c5db02d56ecc4c5bf34007208d5b887185865" is-hex? -> true }T
T{ ramp 0 secret 22 made-key extract-key show-key s" 19ef24a32c717b167f33a91d6f648bdf96596776afdb6377ac434c1c293ccb04" is-hex? -> true }T
made-key ramp 0 answer 42 expand-key
T{ s" 8da4e775a563c18f715f802a063c5a31b8a11f5c5ee1879ec3454e5f3c738d2d9d201395faa4b61a96c8" is-hex? -> true }T
\ Nothing is written behind the result.
answer 64 255 fill  made-key ramp 0 answer 33 expand-key
T{ answer 33 + c@ -> 255 }T
\ expect: error: too many bytes for one key
made-key ramp 0 answer 8161 expand-key

\ ---- ChaCha20, Poly1305 and both together

\ Bytes that are written in hexadecimal go to BYTES-AT.
variable bytes-at
: value ( char -- n ) dup [char] a < if [char] 0 - else 87 - then ;
: hex, { text length -- } length 2/ 0 do text i 2* + dup c@ value 16 * swap 1+ c@ value + bytes-at @ c! 1 bytes-at +! loop ;
create nonce 12 allot  create extra 12 allot  create sealed 600 allot
: into ( address -- ) bytes-at ! ;
: start-of ( address -- ) answer 64 move ;

\ The example in section 2.4.2 of RFC 8439, and the encryption of zeros, which shows the bytes of ChaCha20 themselves
nonce into s" 000000000000004a00000000" hex,
: sunscreen ( -- text length ) s" Ladies and Gentlemen of the class of '99: If I could offer you only one tip for the future, " ;
: put-sunscreen ( -- ) sunscreen sealed swap move  s" sunscreen would be it." sealed sunscreen nip + swap move ;
114 constant sun-size
ramp nonce 1 start-cipher  put-sunscreen  sealed sun-size mix-with-cipher
T{ sealed start-of s" 6e2e359a2568f98041ba0728dd0d6981e97e7aec1d4360c20a27afccfd9fae0b" is-hex? -> true }T
T{ sealed 64 + start-of s" 07ca0dbf500d6a6156a38e088a22b65e52bc514d16ccf806818ce91ab7793736" is-hex? -> true }T
T{ sealed 98 + start-of s" 0bbf74a35be6b40b8eedf2785e42874d" is-hex? -> true }T
\ The pieces may have other lengths than a block, if each but the last is a multiple of 64. No byte behind the end changes.
sealed 600 erase  ramp nonce 0 start-cipher  sealed 128 mix-with-cipher  sealed 128 + 0 mix-with-cipher  sealed 128 + 71 mix-with-cipher
T{ sealed 120 + start-of s" ea212c4cf07d41b769a6749f3f630f4122cafe28ec4dc47e26d4346d70b98c73" is-hex? sealed 190 + start-of s" c4edc8ed064c6e939d00000000000000" is-hex? -> true true }T
T{ clear-cipher cipher cipher-key @ -> 0 }T

\ Poly1305 alone: sums close to the limits of the calculation, as in appendix A.3 of RFC 8439
create tag-test 32 allot
: tagged ( length -- ) tag-test start-tag sealed swap add-to-tag answer finish-tag ;
tag-test into s" 0200000000000000000000000000000000000000000000000000000000000000" hex,
sealed into
s" ffffffffffffffffffffffffffffffff" hex,
T{ 16 tagged s" 03000000000000000000000000000000" is-hex? -> true }T
tag-test into s" 02000000000000000000000000000000ffffffffffffffffffffffffffffffff" hex,
sealed into
s" 02000000000000000000000000000000" hex,
T{ 16 tagged s" 03000000000000000000000000000000" is-hex? -> true }T
tag-test into s" 0100000000000000000000000000000000000000000000000000000000000000" hex,
sealed into
s" fffffffffffffffffffffffffffffffff0ffffffffffffffffffffffffffffff11000000000000000000000000000000" hex,
T{ 48 tagged s" 05000000000000000000000000000000" is-hex? -> true }T
tag-test into s" 0100000000000000000000000000000000000000000000000000000000000000" hex,
sealed into
s" fffffffffffffffffffffffffffffffffbfefefefefefefefefefefefefefefe01010101010101010101010101010101" hex,
T{ 48 tagged s" 00000000000000000000000000000000" is-hex? -> true }T
tag-test into s" 0200000000000000000000000000000000000000000000000000000000000000" hex,
sealed into
s" fdffffffffffffffffffffffffffffff" hex,
T{ 16 tagged s" faffffffffffffffffffffffffffffff" is-hex? -> true }T
tag-test into s" 0100000000000000040000000000000000000000000000000000000000000000" hex,
sealed into
s" e33594d7505e43b900000000000000003394d7505e4379cd01000000000000000000000000000000000000000000000001000000000000000000000000000000" hex,
T{ 64 tagged s" 14000000000000005500000000000000" is-hex? -> true }T
tag-test into s" ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff" hex,
sealed into
s" ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff" hex,
s" ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff" hex,
T{ 128 tagged s" f8aaa2240c6c4b3a9de57476ea806eb4" is-hex? -> true }T

\ The example in section 2.8.2
tag-test into s" 808182838485868788898a8b8c8d8e8f909192939495969798999a9b9c9d9e9f" hex,
nonce into s" 070000004041424344454647" hex,
extra into s" 50515253c0c1c2c3c4c5c6c7" hex,
: parts ( -- key nonce extra length text length ) tag-test nonce extra 12 sealed sun-size ;
: is-sunscreen? ( -- flag ) answer 64 erase  sealed sunscreen nip sunscreen text=  sealed 92 + 22 s" sunscreen would be it." text= and ;
put-sunscreen  T{ parts seal -> }T
T{ sealed start-of s" d31a8d34648e60db7b86afbc53ef7ec2a4aded51296e08fea9e2b5a736ee62d6" is-hex? -> true }T
T{ sealed 98 + start-of s" def08e4b7a9de576d26586cec64b61161ae10b594f09e26a7e902ecbd0600691" is-hex? -> true }T
T{ parts unseal is-sunscreen? -> true true }T

\ Every changed bit of the text, the tag and the extra bytes is noticed, and the text then stays encrypted.
: flip ( bit address -- ) over 3 rshift +  1 rot 7 and lshift  over c@ xor swap c! ;
: unnoticed ( address bits -- n ) 0 -rot 0 do i over flip  parts unseal if swap 1+ swap then  i over flip loop drop ;
put-sunscreen parts seal
T{ sealed sun-size tag-size + 8 * unnoticed extra 96 unnoticed nonce 96 unnoticed tag-test 256 unnoticed -> 0 0 0 0 }T
T{ sealed start-of s" d31a8d34648e60db7b86afbc53ef7ec2a4aded51296e08fea9e2b5a736ee62d6" is-hex? parts unseal is-sunscreen? -> true true true }T

\ Every length, compared with the sum of all sealed texts from Python
: with-length ( n -- ) >r  ramp sealed r@ move  ramp nonce ramp r@ 2/ sealed r> seal ;
variable check-sum
: add-all ( n -- ) tag-size + 0 do check-sum @ 31 * sealed i + c@ + $ffffffff and check-sum ! loop ;
: all-lengths ( -- sum ) 0 check-sum !  200 0 do i with-length i add-all loop check-sum @ ;
T{ all-lengths -> 636161747 }T
: open-all ( -- n ) 0 200 0 do i with-length  ramp nonce ramp i 2/ sealed i unseal  sealed i ramp i text= and 0= if 1+ then loop ;
T{ open-all -> 0 }T

\ The same in a process, which is where applications use the library
put-sunscreen parts seal
: open-there ( -- flag flag ) parts unseal is-sunscreen? ;
process constant opener
T{ 0 2 ' open-there opener in-process opener end-process -> true true }T
T{ ramp ramp 9 same-bytes? ramp ramp 1+ 9 same-bytes? ramp ramp 1+ 0 same-bytes? -> true false true }T
