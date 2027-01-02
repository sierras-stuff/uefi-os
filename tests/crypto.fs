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
