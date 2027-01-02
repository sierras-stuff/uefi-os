\ DER (X.690): data as elements, which consist of a kind, a length and the contents. The contents can be elements, too.
\ Nothing here can be trusted. DAMAGED-IF gives up without a message, as in the library BINARY.

0 value der-at  0 value der-end          \ the elements that are read now

2 constant der-integer                   3 constant der-bits
4 constant der-bytes                     5 constant der-nothing
6 constant der-identifier                1 constant der-flag
23 constant der-short-time              24 constant der-long-time
$30 constant der-sequence

: use-elements ( address length -- ) over + to der-end to der-at ;
: no-more? ( -- flag ) der-at der-end = ;
: no-more ( -- ) no-more? 0= damaged-if ;
: next-kind ( -- n ) no-more? if 0 else der-at c@ then ;      \ 0 if nothing is left

: der-byte ( -- n ) no-more? damaged-if  der-at c@  1 +to der-at ;
: der-length { | n count -- n } \ Lengths from 128 on follow in one to three bytes. Each length can only be written in one way.
  der-byte to n  n 128 < if n exit then
  n 128 - to count  count 1 4 within 0= damaged-if
  0 to n  count 0 do n 256 * der-byte + to n loop
  n  dup 128 < damaged-if  count 1 > if dup count 1- 8 * rshift 0= damaged-if then ;

: element ( kind -- address length ) \ the contents of the next one, which has to be of this kind
  der-byte <> damaged-if  der-length { length }
  length der-end der-at - > damaged-if
  der-at length  length +to der-at ;
: whole-element ( kind -- address length ) \ the same with the kind and the length
  der-at swap element + over - ;
: skip-if ( kind -- ) next-kind over = if element 2drop else drop then ;

\ Numbers can be negative in DER, but not here. Their highest byte comes first.
: positive ( -- address length ) der-integer element  dup 0= damaged-if  over c@ 127 > damaged-if ;
: small-positive ( -- n ) positive  dup 4 > damaged-if  0 -rot bounds ?do 256 * i c@ + loop ;
: der-flag? ( -- flag ) der-flag element 1 <> damaged-if c@ 0<> ;
\ A row of bits begins with the number of those that are missing at the end.
: whole-bytes ( -- address length ) der-bits element  dup 0= damaged-if  over c@ 0<> damaged-if  1- swap 1+ swap ;
