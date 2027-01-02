\ The library for cryptography, second part: what the signatures in certificates need. The signatures come from
\ tools/testing/make-test-certificates.py.
new
include libraries/crypto/main.fs
default-words
look-inside crypto-words internals

\ SHA-512 and SHA-384, around the end of a block and for a long text. The results from Python are added up.
create ramp 300 allot
: fill-ramp ( -- ) 300 0 do i ramp i + c! loop ;
fill-ramp
64 buffer: answer
: first-cell ( -- n ) answer net-l@ 32 lshift answer 4 + net-l@ or ;
T{ s" abc" answer sha512 first-cell s" abc" answer sha384 first-cell -> $ddaf35a193617aba $cb00753f45a35e8b }T
: all-bytes ( size -- n ) 0 swap 0 do 31 * answer i + c@ + $ffffffff and loop ;
: all-lengths ( hash -- n ) { hash } 0 300 0 do ramp i answer hash hash-with  hash hash-bytes all-bytes + loop ;
T{ with-sha256 all-lengths with-sha384 all-lengths with-sha512 all-lengths -> 620123948776 626843886270 641659577754 }T

\ ---- Signatures. Right ones have to be accepted, and wrong ones refused.
0 value record
: next-byte ( -- n ) record c@  1 +to record ;
: next-part ( -- address length ) record 2 + record w@  2dup + to record ;
0 enum: rsa-key pss-key p256-key p384-key
most-digest buffer: digest
: signed? { kind hash key key-length text length signature size -- flag }
  text length digest hash hash-with
  kind pss-key > if
    digest hash hash-bytes  signature size 2/  over over +  size 2/  key key-length
    kind p256-key = if p256 else p384 then ecdsa-signed? exit then
  key 2 + key w@  2dup +  key-length 2 - key w@ - use-rsa-key 0= if false exit then
  digest hash signature size  kind rsa-key = if rsa-signed? else rsa-pss-signed? then ;
: check-record ( -- flag ) \ whether the answer is as it should be
  next-byte next-byte next-byte { kind hash right }
  kind hash next-part next-part next-part signed?  right 0<> = ;
0 value first-wrong
: wrong-answers { | count -- n count }
  s" shared:certificates/signatures.bin" read-file drop to record  record w@ to count  2 +to record
  -1 to first-wrong
  0 count 0 do check-record 0= if 1+  first-wrong 0< if i to first-wrong then then loop  count ;
T{ wrong-answers first-wrong -> 0 679 -1 }T

\ Every bit counts in a comparison, also the one in which upper and lower case differ.
create small-a 1 , $41 , 0 , 0 ,  create large-a 1 , $61 , 0 , 0 ,
p256 curve-field use-modulus
T{ small-a large-a same-number? small-a small-a same-number? -> false true }T
\ The same for what a signature contains, without the key: the message is made by hand.
2048 to rsa-bits  256 to rsa-bytes
digest 32 char a fill
: give-message ( change -- ) { change }
  rsa-message 256 255 fill  0 rsa-message c!  1 rsa-message 1+ c!  0 rsa-message 204 + c!
  hash-name rsa-message 205 + 19 move  $31 rsa-message 206 + c!  1 rsa-message 219 + c!  32 rsa-message 223 + c!
  rsa-message 224 + 32 [char] a fill  change rsa-message 255 + c! ;
T{ char a give-message digest with-sha256 right-message?  char A give-message digest with-sha256 right-message? -> true false }T
