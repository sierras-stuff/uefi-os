\ Checking signatures with ECDSA (FIPS 186-5), on the curves P-256 and P-384.
\
\   digest length r length s length key length curve ecdsa-signed?     -- flag. KEY is a point: the byte 4, x and y
\
\ The points with y^2 = x^3 - 3x + b can be added: a line through two of them meets the curve in a third one. Formulas with fractions would need
\ divisions, so a point has three numbers X, Y and Z, and stands for x = X/Z^2 and y = Y/Z^3. Z is 0 for the point that changes nothing.

48 constant coordinate-size
structure
  coordinate-size bytes: point-x
  coordinate-size bytes: point-y
  coordinate-size bytes: point-z
end-structure point-size

structure
  modulus-size bytes: curve-field        \ for the coordinates
  modulus-size bytes: curve-order        \ for the factors
  coordinate-size bytes: curve-b
  point-size bytes: curve-base
end-structure curve-size

create numbers256
$ffffffffffffffff , $00000000ffffffff , $0000000000000000 , $ffffffff00000001 ,  \ the modulus of the coordinates
$f3b9cac2fc632551 , $bce6faada7179e84 , $ffffffffffffffff , $ffffffff00000000 ,  \ the order: how many points there are
$3bce3c3e27d2604b , $651d06b0cc53b0f6 , $b3ebbd55769886bc , $5ac635d8aa3a93e7 ,  \ b
$f4a13945d898c296 , $77037d812deb33a0 , $f8bce6e563a440f2 , $6b17d1f2e12c4247 ,  \ x of the base point
$cbb6406837bf51f5 , $2bce33576b315ece , $8ee7eb4a7c0f9e16 , $4fe342e2fe1a7f9b ,  \ y of the base point
create numbers384
$00000000ffffffff , $ffffffff00000000 , $fffffffffffffffe , $ffffffffffffffff , $ffffffffffffffff , $ffffffffffffffff ,  \ the modulus of the coordinates
$ecec196accc52973 , $581a0db248b0a77a , $c7634d81f4372ddf , $ffffffffffffffff , $ffffffffffffffff , $ffffffffffffffff ,  \ the order: how many points there are
$2a85c8edd3ec2aef , $c656398d8a2ed19d , $0314088f5013875a , $181d9c6efe814112 , $988e056be3f82d19 , $b3312fa7e23ee7e4 ,  \ b
$3a545e3872760ab7 , $5502f25dbf55296c , $59f741e082542a38 , $6e1d3b628ba79b98 , $8eb1c71ef320ad74 , $aa87ca22be8b0537 ,  \ x of the base point
$7a431d7c90ea0e5f , $0a60b1ce1d7e819d , $e9da3113b5f0b8c0 , $f8f41dbd289a147c , $5d9e98bf9292dc29 , $3617de4a96262c6f ,  \ y of the base point

curve-size buffer: p256  curve-size buffer: p384
0 value curve

\ The numbers above have the lowest cell first, and NEW-MODULUS wants the highest byte first.
coordinate-size buffer: reversed
: set-modulus { from count modulus -- }
  count 8 * 0 do from i + c@  reversed count 8 * + 1- i - c! loop
  reversed count 8 * modulus new-modulus drop ;
: into-field ( from to -- ) curve curve-field swap convert ;
: set-curve { numbers count new -- }
  new to curve  numbers count 8 * + count curve curve-order set-modulus  numbers count curve curve-field set-modulus
  numbers count 16 * + curve curve-b into-field
  numbers count 24 * + curve curve-base point-x into-field
  numbers count 32 * + curve curve-base point-y into-field
  one-cells curve curve-base point-z into-field ;
\ Done once, when the library is loaded
numbers256 4 p256 set-curve  numbers384 6 p384 set-curve

\ ---- Points. F*, F+ and F- work on coordinates.

: f* ( a b result -- ) multiply-modular ;
: f+ ( a b result -- ) add-modular ;
: f- ( a b result -- ) subtract-modular ;
: f-square ( a result -- ) over swap f* ;
: f-double ( a result -- ) over swap f+ ;

coordinate-size buffer: f1  coordinate-size buffer: f2  coordinate-size buffer: f3  coordinate-size buffer: f4
coordinate-size buffer: f5  coordinate-size buffer: f6  coordinate-size buffer: f7  coordinate-size buffer: f8

: double-point { p q -- } \ Q becomes 2P.
  p point-z f1 f-square                  \ Z^2
  p point-y f2 f-square                  \ Y^2
  p point-x f2 f3 f*                     \ X * Y^2
  p point-x f1 f4 f-  p point-x f1 f5 f+  f4 f5 f4 f*  f4 f5 f-double  f4 f5 f4 f+       \ 3 (X - Z^2) (X + Z^2)
  p point-y p point-z f5 f+  f5 f5 f-square  f5 f2 f5 f-  f5 f1 q point-z f-
  f3 f3 f-double  f3 f3 f-double         \ 4 X Y^2
  f4 f5 f-square  f3 f6 f-double  f5 f6 q point-x f-
  f3 q point-x f5 f-  f4 f5 f5 f*
  f2 f2 f-square  f2 f2 f-double  f2 f2 f-double  f2 f2 f-double
  f5 f2 q point-y f- ;

: copy-point ( from to -- ) point-size move ;
: nowhere? ( p -- flag ) point-z zero? ;

: add-points { p q sum -- }
  p nowhere? if q sum copy-point exit then
  q nowhere? if p sum copy-point exit then
  p point-z f1 f-square  q point-z f2 f-square
  p point-x f2 f3 f*  q point-x f1 f4 f*
  q point-z f2 f2 f*  p point-y f2 f5 f*
  p point-z f1 f1 f*  q point-y f1 f6 f*
  f4 f3 f4 f-  f6 f5 f6 f-               \ the differences of x and y
  f4 zero? if
    f6 zero? if p sum double-point else sum point-size erase then exit
  then
  p point-z q point-z f7 f*  f7 f4 sum point-z f*
  f4 f1 f-square  f1 f4 f4 f*  f3 f1 f3 f*
  f6 f7 f-square  f7 f4 f7 f-  f3 f8 f-double  f7 f8 sum point-x f-
  f3 sum point-x f3 f-  f6 f3 f3 f*  f5 f4 f5 f*
  f3 f5 sum point-y f- ;

point-size buffer: key-point
point-size buffer: both-points
point-size buffer: total
coordinate-size buffer: factor1  coordinate-size buffer: factor2

: factor-bit { factor n -- bit } factor n 64 / 8 * + @  n 63 and rshift 1 and ;

\ Both products at once: for each bit, the sum is doubled, and the points whose factors have this bit are added.
: add-products ( -- ) \ TOTAL = FACTOR1 * the base point + FACTOR2 * the key
  curve curve-base key-point both-points add-points
  total point-size erase
  number-bytes 8 * 0 do
    total total double-point
    number-bytes 8 * 1- i -  factor1 over factor-bit  factor2 rot factor-bit 2* or
    case
      1 of total curve curve-base total add-points endof
      2 of total key-point total add-points endof
      3 of total both-points total add-points endof
    endcase
  loop ;

: use-key { key length -- flag } \ whether this is a point of the curve
  length number-bytes 2* 1+ <> if false exit then
  key c@ 4 <> if false exit then
  key 1+ number-bytes f1 bytes>number drop  key 1+ number-bytes + number-bytes f2 bytes>number drop
  f1 in-range? f2 in-range? and 0= if false exit then
  f1 key-point point-x into-field  f2 key-point point-y into-field  one-cells key-point point-z into-field
  key-point point-x f1 f-square  f1 key-point point-x f1 f*
  key-point point-x f2 f-double  key-point point-x f2 f2 f+  f1 f2 f1 f-  f1 curve curve-b f1 f+
  key-point point-y f2 f-square  f1 f2 same-number? ;

coordinate-size buffer: number-r  coordinate-size buffer: number-s
coordinate-size buffer: exponent
: good-factor { address length number -- flag } \ at least 1, and less than the order
  address length number bytes>number 0= if false exit then  number in-range? number zero? 0= and ;

: ecdsa-signed? { digest digest-length r r-length s s-length key key-length new -- flag }
  new to curve  curve curve-field use-modulus
  key key-length use-key 0= if false exit then
  curve curve-order use-modulus
  r r-length number-r good-factor  s s-length number-s good-factor  and 0= if false exit then
  \ 1/s is s to the power of the order less 2.
  curve curve-order modulus-number exponent copy-number  -2 exponent +!
  number-s curve curve-order number-s convert
  number-s exponent cells-now @ f8 power-modular
  \ If the hash is longer than the order, only its beginning counts.
  digest digest-length number-bytes min f7 bytes>number drop
  f7 curve curve-order f7 convert  f7 f8 factor1 f*  factor1 factor1 convert-back
  number-r f8 factor2 f*                 \ R is not converted, so the product does not need to be converted back.
  curve curve-field use-modulus
  add-products  total nowhere? if false exit then
  \ x modulo the order has to be r. X = r * Z^2 avoids a division. X can also be r and the order.
  total point-z f1 f-square
  number-r f2 into-field  f2 f1 f2 f*  f2 total point-x same-number? if true exit then
  number-r curve curve-order modulus-number f3 cells-now @ add-cells if false exit then
  f3 in-range? 0= if false exit then
  f3 f2 into-field  f2 f1 f2 f*  f2 total point-x same-number? ;

export p256 p384 ecdsa-signed?
