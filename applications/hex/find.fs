\ Finding bytes, and going to an offset

60 constant pattern-size
pattern-size field: pattern-field        \ what was typed
20 field: offset-field
variable find-text                       \ whether that is a text instead of numbers
create pattern pattern-size allot        \ the bytes to look for
0 value pattern-length

: digit-of ( char -- n true | false ) \ in hexadecimal
  capital dup [char] 0 [char] 9 1+ within if [char] 0 - true exit then
  dup [char] A [char] F 1+ within if [char] A - 10 + true else drop false then ;
\ Blanks do not matter, so "4d 5a" and "4d5a" are the same.
: bad-pattern ( -- ) true abort" type two hexadecimal digits for each byte" ;
: read-digits { text length | digits place -- }
  0 to digits
  length 0 ?do
    text i + c@ dup bl = if drop else
      digit-of 0= if bad-pattern then
      digits 2/ pattern + to place
      digits 1 and if place c@ 4 lshift or then  place c!  1 +to digits
    then
  loop
  digits 1 and if bad-pattern then  digits 2/ to pattern-length ;
: read-pattern ( -- )
  0 to pattern-length
  pattern-field field-text  find-text @ if dup to pattern-length pattern swap move else read-digits then
  pattern-length 0= abort" there is nothing to look for" ;

\ Capital and small letters are different bytes.
: match? { address -- flag }
  pattern-length 0 ?do address i + c@ pattern i + c@ <> if false exit then loop true ;
: match-end ( -- n ) hx-length pattern-length - 1+ 0 max ;      \ no match can start here or later
: match-after { from -- offset | -1 } \ or there
  begin from match-end < while
    from hx-at  match-end from -  pattern c@ scan 0= if drop -1 exit then
    hx-bytes - to from
    from hx-at match? if from exit then
    1 +to from
  repeat -1 ;
: match-before ( offset -- offset | -1 )
  match-end min
  begin dup while 1- dup hx-at match? if exit then repeat drop -1 ;
: show-match ( offset | -1 -- )
  dup 0< if drop s" not found" say else go-to-byte  pattern-length to hx-found then ;

\ At the end of the file, these go on from the other end, and say so.
: (find-next) ( -- )
  read-pattern  0 doc-status c!
  hx-cursor hx-found 0<> 1 and +  match-after dup 0< if drop
    0 match-after dup 0< 0= if s" went on from the start" say then
  then show-match ;
: (find-previous) ( -- )
  read-pattern  0 doc-status c!
  hx-cursor match-before dup 0< if drop
    match-end match-before dup 0< 0= if s" went on from the end" say then
  then show-match ;
: find-next     ( -- ) ['] (find-next) catch if say-error then ;
: find-previous ( -- ) ['] (find-previous) catch if say-error then ;

\ The offset is hexadecimal, as in the window. With # in front, it is decimal.
: read-offset { | before number? -- n }
  base @ to before  hex  offset-field field-text text>n to number?  before base !
  number? 0= abort" that is no number"  dup 0 hx-length within 0= abort" the file has no such byte" ;
: (go) ( -- ) read-offset go-to-byte  0 doc-status c! ;
