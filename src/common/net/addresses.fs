\ Addresses as text

: .address ( address -- )
  base @ >r decimal
  0 24 do dup i rshift 255 and 0 .r  i if [char] . emit then -8 +loop drop
  r> base ! ;

\ "10.0.2.2" as an address
: small-number { text length | n -- n true | false } \ up to 255, in decimal
  length 1 4 within 0= if false exit then
  text length bounds do
    i c@ [char] 0 - dup 10 u< 0= if drop false exit then  n 10 * + to n
  loop  n 256 < if n true else false then ;
: text>address { text length | address -- address true | false }
  text length [char] . count-char 3 <> if false exit then
  text length 4 0 do                     \ what is left
    [char] . split small-number 0= if 2drop false exit then
    address 8 lshift or to address
  loop 2drop  address true ;
