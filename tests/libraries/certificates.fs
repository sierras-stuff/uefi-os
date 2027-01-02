\ Reading certificates and checking who has signed them. They come from tools/testing/make-test-certificates.py, with a hash of everything that
\ another program reads from each.
new
include libraries/binary/binary.fs
include libraries/crypto/main.fs
include libraries/certificates/main.fs
default-words
look-inside binary-words internals crypto-words internals certificate-words internals

0 value bundle  0 value bundle-size
: get-bundle ( -- ) s" shared:certificates/certificates.bin" read-file to bundle-size to bundle ;
get-bundle
: nth-record ( n -- address ) bundle 2 + swap 0 ?do dup 34 + w@ 36 + + loop ;
: nth-certificate ( n -- address length ) nth-record 36 + dup 2 - w@ ;
certificate-size buffer: this  certificate-size buffer: issuer

\ The same summary as in the script
hash-size buffer: parts  8 buffer: one-number  32 buffer: summary
: add-pair ( pair -- ) pair@ parts add-to-hash ;
: add-number ( n -- ) one-number !  one-number 8 parts add-to-hash ;
: as-bit ( flag -- n ) if 1 else 0 then ;
: summarize ( -- )
  parts start-hash  this cert-signed add-pair  this cert-issuer add-pair  this cert-subject add-pair  this cert-signature add-pair
  this cert-from @ add-number  this cert-until @ add-number  this cert-key-kind @ add-number
  this cert-authority @ as-bit add-number  this cert-below @ add-number
  this cert-signs-data @ as-bit add-number  this cert-for-servers @ as-bit add-number  this cert-strange @ as-bit add-number
  this cert-key-kind @ rsa-key = if this cert-key pair@ over c@ 0= if 1- swap 1+ swap then parts add-to-hash then
  parts summary finish-hash ;
: right-summary? ( n -- flag ) dup nth-certificate this read-certificate if summarize nth-record 2 + summary 32 same-bytes? else drop false then ;
: all-right ( -- n ) 0 bundle w@ 0 do i right-summary? if 1+ then loop ;
\ Each certificate against each key. Several certificates have the same key, so 18 others fit as well. Nothing signed with the curve P-521
\ can be checked, and two issuers have the same name but different keys.
: signers ( -- right wrong )
  0 0 bundle w@ 0 do
    i nth-certificate this read-certificate drop
    bundle w@ 0 do
      i nth-certificate issuer read-certificate drop
      this issuer signed-by? if j nth-record w@ i = if swap 1+ swap else 1+ then then
    loop
  loop ;
T{ all-right signers -> 13 12 18 }T

\ Every changed byte has to be noticed, either when reading or by the signature, and so has every missing end.
2000 buffer: changed
: accepted? ( length -- flag ) changed swap this read-certificate if this issuer signed-by? else false then ;
: changes { mask | address length -- n }
  3 nth-certificate issuer read-certificate drop  5 nth-certificate to length to address
  0 length 0 do
    address changed length move  changed i + dup c@ mask xor swap c!  length accepted? if 1+ then
  loop ;
: cuts { | address length -- n }
  5 nth-certificate to length to address  address changed length move  0 length 0 do i accepted? if 1+ then loop ;
T{ 1 changes 128 changes 255 changes cuts -> 0 0 0 0 }T
T{ 5 nth-certificate nip 5 nth-certificate drop changed 2 pick move accepted? -> true }T
\ Lengths and times that are written in a wrong way
: reads? ( xt address length -- flag ) use-elements catch refused? 0= ;
create long-length 2 c, $81 c, 3 c, 1 c, 2 c, 3 c,
create negative 2 c, 1 c, $80 c,
create endless 2 c, $80 c, 1 c, 0 c, 0 c,
: one-integer ( -- ) positive 2drop ;
T{ ' one-integer long-length 6 reads? ' one-integer negative 3 reads? ' one-integer endless 5 reads? -> false false false }T
: time? ( text length -- n true | false ) use-elements ['] read-time catch ?dup if refused? drop false else true then ;
create a-time 15 c, 20 allot
: as-time ( text length kind -- text length ) a-time c!  dup a-time 1+ c!  a-time 2 + swap move  a-time dup 1+ c@ 2 + ;
T{ s" 491231235959Z" 23 as-time time? s" 500101000000Z" 23 as-time time? -> 20491231235959 true 19500101000000 true }T
T{ s" 20500101000000Z" 24 as-time time? s" 2050010100000xZ" 24 as-time time? -> 20500101000000 true false }T
T{ s" 4912312359+1Z" 23 as-time time? s" 491231235959+" 23 as-time time? -> false false }T

\ ---- What servers sign to prove that a certificate is theirs, with each method of TLS and the key of each kind
0 value record
: next-part ( -- address length ) record 2 + record w@  2dup + to record ;
: proof-right? ( -- flag ) \ whether the answer is as it should be
  record w@ record 2 + c@ { method right }  3 +to record
  next-part this read-certificate drop
  next-part method next-part this proven?  right 0<> = ;
: wrong-proofs { | count -- n count }
  s" shared:certificates/proofs.bin" read-file drop to record  record w@ to count  2 +to record
  0 count 0 do proof-right? 0= if 1+ then loop  count ;
T{ wrong-proofs -> 0 76 }T

\ ---- Names
T{ s" gate.test" s" Gate.TEST" fits? s" gate.test" s" gate.tes" fits? s" gate.test" s" a.gate.test" fits? -> true false false }T
T{ s" *.gate.test" s" a.gate.test" fits? s" *.gate.test" s" gate.test" fits? s" *.gate.test" s" a.b.gate.test" fits? -> true false false }T
T{ s" *.gate.test" s" .gate.test" fits? s" *.test" s" gate.test" fits? s" *" s" gate" fits? s" g*.a.test" s" gx.a.test" fits? -> false false false false }T
T{ s" *.gate.test" s" " fits? s" " s" " fits? s" *.gate.test" s" *.gate.test" fits? -> false false true }T

\ ---- Days before and after
T{ 2027 1 1 day-before 2028 3 1 day-before -> 2026 12 31 2028 2 29 }T
T{ 2100 2 28 day-after 2026 12 31 day-after 2026 4 30 day-after -> 2100 3 1 2027 1 1 2026 5 1 }T
T{ 5 4 3 1 1 2027 set-times earliest latest -> 20261231030405 20270102030405 }T

\ ---- The list of the system. All of its certificates have to be readable, and allowed to sign others.
need-authorities
: usable-authorities { | next here end -- usable all }
  authorities to next  next authorities-length + to end  0 0
  begin next end < while
    next to here  next end over - use-elements der-sequence element 2drop der-at to next  1+
    here next over - this read-certificate if this cert-authority @ this cert-strange @ 0= and if swap 1+ swap then then
  repeat ;
T{ usable-authorities -> 118 118 }T
