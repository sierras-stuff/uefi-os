\ Writing numbers as text, in the base that BASE says.

\ Each task has room for the result of N>TEXT, and as much again for printing, so that a
\ number can be printed without losing that result. 64 digits in base 2, and a sign:
65 constant number-size

: check-base ( -- )
  base @ 2 37 within 0= dup if decimal then
  abort" BASE must be from 2 to 36; it is now 10" ;
: digit ( n -- char ) dup 10 < if [char] 0 else [char] a 10 - then + ;
: put-digits ( n end -- start ) \ the last digit first
  begin
    1- over base @ umod digit over c!
    swap base @ u/ swap  over 0=
  until nip ;
: number-text { n signed? end | negative? -- text length }
  check-base  signed? n 0< and to negative?
  negative? if n negate to n then
  n end put-digits  negative? if 1- [char] - over c! then  end over - ;

: n>text ( n -- text length ) true number-buffer number-size + number-text ;
: print-number ( n width signed? -- )
  swap >r  number-buffer number-size 2* + number-text
  r> over - spaces type ;

: .    ( n -- ) 0 true print-number space ;
: u.   ( n -- ) 0 false print-number space ;
: .r   ( n width -- ) true print-number ;
: u.r  ( n width -- ) false print-number ;
: ?    ( address -- ) @ . ;
: .s   ( -- )
  ." <" base @ decimal depth 1- 0 .r base ! ." > "
  depth 0 ?do depth i - 1- pick . loop ;

: dump-line ( address -- ) \ 16 bytes, as numbers and as characters
  cr dup 0 u.r ." : "
  16 0 do dup i + c@ dup 16 < if ." 0" then 0 u.r space loop
  16 0 do dup i + c@ dup printable? 0= if drop [char] . then emit loop drop ;
: dump ( address length -- )
  base @ >r hex  bounds ?do i dump-line 16 +loop  r> base ! ;

forth-list move-words n>text . u. .r u.r ? .s dump
