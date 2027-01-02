\ Checking signatures with RSA (RFC 8017). The signature to the power of the public exponent, modulo the public modulus, is a row of bytes
\ with the hash of the text in it. Only the owner of the secret key can find such a signature.
\
\   modulus length exponent length use-rsa-key      -- flag, which is false if the key is not usable
\   digest hash signature length rsa-signed?        -- flag
\   digest hash signature length rsa-pss-signed?    -- flag, for the newer form that TLS uses

2048 constant least-bits                 \ Shorter keys are not safe any more.
modulus-size buffer: rsa-modulus
0 value rsa-bits  0 value rsa-bytes
variable rsa-exponent
most-bytes buffer: rsa-number
most-bytes buffer: rsa-message           \ what the signature contains
most-bytes buffer: rsa-wanted            \ and what it should contain

: count-bits ( n -- n ) 0 begin over while 1+ swap 1 rshift swap repeat nip ;
: use-rsa-key { modulus length exponent exponent-length -- flag }
  modulus length rsa-modulus new-modulus 0= if false exit then
  number-bytes 8 * 64 -  rsa-modulus modulus-number number-bytes + 8 - @ count-bits + to rsa-bits
  rsa-bits 7 + 8 / to rsa-bytes
  exponent-length 8 > rsa-bits least-bits < or if false exit then
  0 exponent-length 0 ?do 8 lshift exponent i + c@ or loop rsa-exponent !
  rsa-exponent @ 1 and 0<>  rsa-exponent @ 3 u< 0= and ;

: open-signature { signature length -- flag }
  rsa-modulus use-modulus
  length rsa-bytes <> if false exit then
  signature length rsa-number bytes>number drop  rsa-number in-range? 0= if false exit then
  rsa-number rsa-modulus rsa-number convert
  rsa-number rsa-exponent 1 rsa-number power-modular
  rsa-number rsa-number convert-back
  rsa-number rsa-message rsa-bytes number>bytes  true ;

\ The older form: 0, 1, many bytes with all bits set, 0, the name of the hash, and the hash. All of this is compared, as
\ programs that only looked for the hash have accepted signatures that were made without the key.
create hash-name $30 c, 0 c, $30 c, $0d c, 6 c, 9 c, $60 c, $86 c, $48 c, 1 c, $65 c, 3 c, 4 c, 2 c, 0 c, 5 c, 0 c, 4 c, 0 c,
19 constant hash-name-size
: right-message? { digest hash | size at -- flag }
  hash hash-bytes to size
  rsa-wanted rsa-bytes 255 fill  0 rsa-wanted c!  1 rsa-wanted 1+ c!
  rsa-wanted rsa-bytes + size - hash-name-size - to at
  0 at 1- c!  hash-name at hash-name-size move
  size 17 + at 1+ c!  hash 1+ at 14 + c!  size at 18 + c!
  digest at hash-name-size + size move
  rsa-message rsa-wanted rsa-bytes same-bytes? ;
: rsa-signed? ( digest hash signature length -- flag ) open-signature if right-message? else 2drop false then ;

\ The newer form (PSS): the hash also covers random bytes, which are in the message under a mask that follows from the hash.
most-digest 4 + buffer: mask-input
most-digest buffer: mask-part
: unmask { place length seed hash | size -- } \ combines LENGTH bytes with a mask from the seed
  hash hash-bytes to size  seed mask-input size move
  length size + 1- size / 0 ?do
    i mask-input size + net-l!  mask-input size 4 + mask-part hash hash-with
    length i size * - size min 0 do  mask-part i + c@  place j size * + i + dup c@ rot xor swap c! loop
  loop ;

: top-bits ( -- n ) rsa-bits 1- 7 and ?dup 0= if 8 then ; \ how many bits of the first byte belong to the message
most-digest 2* 8 + buffer: pss-input
most-digest buffer: pss-digest
: rsa-pss-signed? { digest hash signature length | size message rest at -- flag }
  signature length open-signature 0= if false exit then
  hash hash-bytes to size
  \ The message has one bit less than the modulus, so sometimes one byte less.
  rsa-message to message  rsa-bytes to rest
  rsa-bits 7 and 1 = if message c@ if false exit then  1 +to message  -1 +to rest then
  rest size 2* 2 + < if false exit then
  message rest + 1- c@ $bc <> if false exit then
  rest size - 1- to rest                 \ the part under the mask
  message c@ top-bits rshift if false exit then
  message rest message rest + hash unmask
  message c@  1 top-bits lshift 1- and  message c!
  rest size - 1- to at                   \ Zeros, a 1, and as many random bytes as the hash has
  0 at 0 ?do message i + c@ or loop if false exit then
  message at + c@ 1 <> if false exit then
  pss-input 8 erase  digest pss-input 8 + size move  message at + 1+ pss-input 8 + size + size move
  pss-input size 2* 8 + pss-digest hash hash-with
  pss-digest message rest + size same-bytes? ;

export use-rsa-key rsa-signed? rsa-pss-signed?
