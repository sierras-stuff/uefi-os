\ Reading a certificate. It is read once, and the structure then says where everything is, so the text has to stay in memory.

structure
  cell: pair-address
  cell: pair-length
end-structure pair-size
: pair! ( address length pair -- ) tuck pair-length ! pair-address ! ;
: pair@ ( pair -- address length ) dup pair-address @ swap pair-length @ ;

0 enum: unknown-key rsa-key p256-key p384-key
0 enum: unknown-signature rsa-signature ecdsa-signature

structure
  pair-size bytes: cert-signed           \ what the signature is about
  pair-size bytes: cert-signature
  cell: cert-signature-kind
  cell: cert-hash                        \ for HASH-WITH
  pair-size bytes: cert-issuer           \ as whole elements, as they are only compared
  pair-size bytes: cert-subject
  cell: cert-from                        \ times, such as 20270102153000
  cell: cert-until
  cell: cert-key-kind
  pair-size bytes: cert-key              \ the modulus, or a point
  pair-size bytes: cert-exponent
  pair-size bytes: cert-names            \ elements with the names of the web sites, and other ones
  cell: cert-authority                   \ whether this key may sign other certificates
  cell: cert-below                       \ how many more authorities can follow below this one, or -1 for any number
  cell: cert-signs-data                  \ whether the key may sign the messages of a connection
  cell: cert-for-servers
  cell: cert-strange                     \ whether the certificate has an important part that is not known here
end-structure certificate-size

0 value cert

\ ---- Identifiers, which are numbers in the whole world. Each is stored after its length.
create id-sha256-rsa 9 c, $2a c, $86 c, $48 c, $86 c, $f7 c, $0d c, 1 c, 1 c, 11 c,
create id-sha384-rsa 9 c, $2a c, $86 c, $48 c, $86 c, $f7 c, $0d c, 1 c, 1 c, 12 c,
create id-sha512-rsa 9 c, $2a c, $86 c, $48 c, $86 c, $f7 c, $0d c, 1 c, 1 c, 13 c,
create id-rsa 9 c, $2a c, $86 c, $48 c, $86 c, $f7 c, $0d c, 1 c, 1 c, 1 c,
create id-sha256-ecdsa 8 c, $2a c, $86 c, $48 c, $ce c, $3d c, 4 c, 3 c, 2 c,
create id-sha384-ecdsa 8 c, $2a c, $86 c, $48 c, $ce c, $3d c, 4 c, 3 c, 3 c,
create id-sha512-ecdsa 8 c, $2a c, $86 c, $48 c, $ce c, $3d c, 4 c, 3 c, 4 c,
create id-curve-key 7 c, $2a c, $86 c, $48 c, $ce c, $3d c, 2 c, 1 c,
create id-p256 8 c, $2a c, $86 c, $48 c, $ce c, $3d c, 3 c, 1 c, 7 c,
create id-p384 5 c, $2b c, $81 c, 4 c, 0 c, 34 c,
create id-usage 3 c, $55 c, $1d c, 15 c,
create id-names 3 c, $55 c, $1d c, 17 c,
create id-authority 3 c, $55 c, $1d c, 19 c,
create id-policies 3 c, $55 c, $1d c, 32 c,
create id-purposes 3 c, $55 c, $1d c, 37 c,
create id-any-purpose 4 c, $55 c, $1d c, 37 c, 0 c,
create id-for-servers 8 c, $2b c, 6 c, 1 c, 5 c, 5 c, 7 c, 3 c, 1 c,
: same-data? { a length b b-length -- flag } length b-length = if a b length same-bytes? else false then ;   \ TEXT= would ignore upper and lower case.
: is? ( address length identifier -- flag ) count same-data? ;

: set-method ( hash kind -- ) cert cert-signature-kind ! cert cert-hash ! ;
: read-method ( address length -- ) \ how the signature was made
  use-elements  der-identifier element { id length }
  id length id-sha256-rsa is? if with-sha256 rsa-signature set-method exit then
  id length id-sha384-rsa is? if with-sha384 rsa-signature set-method exit then
  id length id-sha512-rsa is? if with-sha512 rsa-signature set-method exit then
  id length id-sha256-ecdsa is? if with-sha256 ecdsa-signature set-method exit then
  id length id-sha384-ecdsa is? if with-sha384 ecdsa-signature set-method exit then
  id length id-sha512-ecdsa is? if with-sha512 ecdsa-signature set-method then ;

\ ---- Times. Years with two digits are from 1950 to 2049.
: two-digits ( -- n ) der-byte der-byte { a b }
  a [char] 0 [char] 9 1+ within b [char] 0 [char] 9 1+ within and 0= damaged-if  a 10 * b + 528 - ;
: read-time { | length -- n }
  next-kind dup der-long-time = swap der-short-time = or 0= damaged-if
  next-kind der-long-time = if 15 else 13 then to length
  der-at 1+ c@ length <> damaged-if  2 +to der-at  length der-end der-at - > damaged-if
  length 15 = if two-digits 100 * two-digits + else two-digits dup 50 < if 2000 else 1900 then + then
  5 0 do 100 * two-digits + loop
  der-byte [char] Z <> damaged-if ;

\ ---- The key
: read-key { address length | method size key key-length -- }
  address length use-elements  der-sequence element to size to method  whole-bytes to key-length to key  no-more
  method size use-elements  der-identifier element
  2dup id-rsa is? if
    2drop rsa-key cert cert-key-kind !
    key key-length use-elements  der-sequence element no-more use-elements
    positive cert cert-key pair!  positive cert cert-exponent pair!  no-more exit then
  id-curve-key is? if
    next-kind der-identifier <> if exit then
    der-identifier element
    2dup id-p256 is? if p256-key cert cert-key-kind ! then
    id-p384 is? if p384-key cert cert-key-kind ! then
    key key-length cert cert-key pair! then ;

\ ---- Extensions. Those that are marked as important must not be ignored.
: read-authority ( -- )
  der-sequence element no-more use-elements
  next-kind der-flag = if der-flag? cert cert-authority ! then
  next-kind der-integer = if small-positive cert cert-below ! then  no-more ;
: read-usage ( -- ) \ 128 is for signing data, and 4 for certificates
  der-bits element no-more  dup 2 < damaged-if drop 1+ c@
  dup 128 and 0<> cert cert-signs-data !  4 and 0= if false cert cert-authority ! then ;
: read-purposes ( -- )
  der-sequence element no-more use-elements
  false begin no-more? 0= while
    der-identifier element  2dup id-for-servers is? -rot id-any-purpose is? or or
  repeat cert cert-for-servers ! ;
: read-extension { | id length important -- }
  der-identifier element to length to id
  next-kind der-flag = if der-flag? to important then
  der-bytes element no-more use-elements
  id length id-authority is? if read-authority exit then
  id length id-usage is? if exit then    \ read later, as it can take back what the one above says
  id length id-purposes is? if read-purposes exit then
  id length id-names is? if der-sequence element no-more cert cert-names pair! exit then
  id length id-policies is? if exit then
  important if true cert cert-strange ! then ;
: find-usage { | id length -- }
  der-identifier element to length to id  der-flag skip-if
  der-bytes element use-elements  id length id-usage is? if read-usage then ;
: each-element { address length xt | next end -- } \ runs XT for the contents of each sequence
  address to next  address length + to end
  begin next end < while
    next end over - use-elements  der-sequence element  der-at to next  use-elements  xt execute
  repeat ;
: read-extensions ( address length -- )
  use-elements der-sequence element no-more  2dup ['] read-extension each-element  ['] find-usage each-element ;

\ ---- All of it
: read-body { method method-length | times times-length key key-length version -- }
  next-kind $a0 = if $a0 element  3 <> damaged-if  2 + c@ to version  version 2 > damaged-if then
  der-integer element 2drop              \ the number that the issuer has given to the certificate
  der-sequence element  method method-length same-data? 0= damaged-if
  der-sequence whole-element cert cert-issuer pair!
  der-sequence element to times-length to times
  der-sequence whole-element cert cert-subject pair!
  der-sequence element to key-length to key
  $81 skip-if  $82 skip-if
  next-kind $a3 = if $a3 element no-more read-extensions else no-more then
  times times-length use-elements  read-time cert cert-from !  read-time cert cert-until !  no-more
  key key-length read-key
  method method-length read-method ;

: read-all { address length | start body body-length method method-length -- }
  address length use-elements  der-sequence element no-more use-elements
  der-at to start  der-sequence element to body-length to body
  start der-at start - cert cert-signed pair!
  der-sequence element to method-length to method
  whole-bytes cert cert-signature pair!  no-more
  body body-length use-elements  method method-length read-body ;

: read-certificate ( address length certificate -- flag )
  to cert  cert certificate-size erase
  -1 cert cert-below !  true cert cert-signs-data !  true cert cert-for-servers !
  ['] read-all catch ?dup if refused? drop 2drop false else true then ;

export read-certificate certificate-size pair@ unknown-key rsa-key p256-key p384-key
export cert-issuer cert-subject cert-from cert-until cert-key cert-key-kind cert-names cert-authority cert-below
export cert-signs-data cert-for-servers cert-strange
