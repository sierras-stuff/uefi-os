\ X25519 (RFC 7748): two sides agree on a secret, although others can read all that they send.
\
\   secret result public-key                 -- SECRET is 32 random bytes. The result can be sent to the other side
\   secret other result shared-secret        -- OTHER is the public key of the other side, which gets the same result with the two
\                                               other keys. The flag is false if that key was chosen so that everyone knows the result
\
\ A public key is a point on a curve, which is the point 9 added to itself as many times as the secret says. Nobody knows a fast way back.
\ A point is a fraction, whose two parts follow each other, so there is only one division, at the end.

number-size 2* buffer: near-point        \ n times the point
number-size 2* buffer: far-point         \ n + 1 times the point
number-size buffer: start-point
number-size buffer: curve-key
number-size buffer: sum1          number-size buffer: difference1
number-size buffer: sum2          number-size buffer: difference2
create curve-number 121665 , 0 , 0 , 0 ,
create point-nine 9 , 0 , 0 , 0 ,

: lower ( point -- number ) number-size + ;

\ Doubles the near point, and adds both for the far one. The difference between them is always the start.
: climb ( -- )
  near-point dup lower sum1 add-numbers   near-point dup lower difference1 subtract-numbers
  far-point dup lower sum2 add-numbers    far-point dup lower difference2 subtract-numbers
  sum1 difference2 difference2 multiply-numbers
  difference1 sum2 sum2 multiply-numbers
  sum2 difference2 far-point add-numbers          far-point far-point square-number
  difference2 sum2 far-point lower subtract-numbers
  far-point lower far-point lower square-number   far-point lower start-point far-point lower multiply-numbers
  sum1 sum1 square-number                         difference1 difference1 square-number
  sum1 difference1 near-point multiply-numbers
  sum1 difference1 difference1 subtract-numbers
  difference1 curve-number sum2 multiply-numbers  sum2 sum1 sum2 add-numbers
  difference1 sum2 near-point lower multiply-numbers ;

: key-bit ( n -- bit ) 8 /mod curve-key + c@ swap rshift 1 and ;

: forget-points ( -- )
  near-point 64 erase  far-point 64 erase  curve-key 32 erase  long-product 64 erase  inverse-base 32 erase
  sum1 32 erase  sum2 32 erase  difference1 32 erase  difference2 32 erase ;

: shared-secret { secret other result | last -- flag }
  secret curve-key number-size move
  curve-key c@ 248 and curve-key c!                       \ The standard fixes five bits of each secret.
  curve-key 31 + c@ 127 and 64 or curve-key 31 + c!
  other start-point number-size move  start-point 31 + c@ 127 and start-point 31 + c!
  near-point 64 erase  1 near-point c!
  start-point far-point number-size move  far-point lower number-size erase  1 far-point lower c!
  0 to last
  255 0 do
    254 i - key-bit  dup last xor near-point far-point exchange-if  to last
    climb
  loop
  last near-point far-point exchange-if
  near-point lower sum1 invert-number
  near-point sum1 result multiply-numbers  result reduce-number
  forget-points
  0 number-size 0 do result i + c@ or loop 0<> ;

: public-key ( secret result -- ) point-nine swap shared-secret drop ;

export shared-secret public-key
