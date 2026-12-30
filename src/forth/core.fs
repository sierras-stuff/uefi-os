\ The part of the Forth system that is written in Forth. words/ and
\ the C files provide the rest. This file runs at startup.

\ Control structures. A forward branch leaves the address of its target cell
\ on the stack for a later word to fill in; a loop leaves its start address.

: if      postpone 0branch here 0 , ; immediate compile-only
: then    here swap ! ; immediate compile-only
: else    postpone branch here 0 , swap here swap ! ; immediate compile-only
: begin   here ; immediate compile-only
: again   postpone branch , ; immediate compile-only
: until   postpone 0branch , ; immediate compile-only
: while   postpone if swap ; immediate compile-only
: repeat  postpone again postpone then ; immediate compile-only

: [char]  char postpone literal ; immediate compile-only
: [']     ' postpone literal ; immediate compile-only

\ Counted loops. The LEAVEs of a loop form a linked list through their unfilled
\ target cells, starting at the variable LEAVES, which each task has for itself.

: end-loop ( outer-leaves -- )
  begin leaves @ ?dup while dup @ leaves ! here swap ! repeat
  leaves ! ;

: do      leaves @ 0 leaves ! postpone (do) here ; immediate compile-only
: ?do     leaves @ 0 leaves ! postpone (?do) here 0 , leaves ! here
          ; immediate compile-only
: leave   postpone unloop postpone branch here leaves @ , leaves !
          ; immediate compile-only
: loop    postpone (loop) , end-loop ; immediate compile-only
: +loop   postpone (+loop) , end-loop ; immediate compile-only

: case    0 ; immediate compile-only
: of      postpone over postpone = postpone if postpone drop
          ; immediate compile-only
: endof   postpone else ; immediate compile-only
: endcase postpone drop begin ?dup while postpone then repeat
          ; immediate compile-only

\ Numbers and the stack

0 constant false
-1 constant true
32 constant bl

: 0>      0 > ;
: 0<>     0= 0= ;
: <=      > 0= ;
: >=      < 0= ;
: 1+      1 + ;
: 1-      1 - ;
: 2*      1 lshift ;
: abs     dup 0< if negate then ;
: min     2dup > if swap then drop ;
: max     2dup < if swap then drop ;
: within  ( n low high -- flag ) over - >r - r> u< ;
: /mod    2dup mod -rot / ;
: */      ( a b c -- a*b/c ) */mod nip ;
: 2over   3 pick 3 pick ;
: 2swap   rot >r rot r> ;
: tuck    swap over ;

\ Memory

: cells   8 * ;
: cell+   8 + ;
: chars   ;
: char+   1+ ;
: count   ( address -- address+1 length ) dup 1+ swap c@ ;
: erase   0 fill ;
: place-text ( text length address -- ) \ for COUNT to get back
  2dup c! 1+ swap move ;
: buffer: ( size "name" -- ) create allot align ;

\ Structures: memory with parts. Between STRUCTURE and END-STRUCTURE, each line names the next
\ part and says how long it is. The name adds the offset of the part to an address, so
\ "file size @" gets the SIZE of FILE. The structure has as many bytes as its name says.
: structure     ( -- offset ) 0 ;
: bytes:        ( offset n "name" -- offset ) over offset: + ;
: c:            ( offset "name" -- offset ) 1 bytes: ;           \ for C@
: w:            ( offset "name" -- offset ) 2 bytes: ;           \ for W@
: l:            ( offset "name" -- offset ) 4 bytes: ;           \ for L@
: cell:         ( offset "name" -- offset ) 8 bytes: ;
: end-structure ( offset "name" -- ) constant ;
\ Many of one size, all 0 at first. The name takes a number and gives the address of that one.
: table: ( n size "name" -- )
  2dup (table:)  *  here over allot align  swap erase ;

\ Characters and texts

: printable?  ( char -- flag ) bl 127 within ;
: lower-case? ( char -- flag ) [char] a [char] z 1+ within ;
: capital     ( char -- char ) dup lower-case? if 32 - then ;

: bounds    ( address length -- end address ) over + swap ;     \ for DO
: last-char ( text length -- char ) + 1- c@ ;
: /string   ( text length n -- text length ) tuck - >r + r> ;   \ without the first n
: -trailing ( text length -- text length ) \ without the blanks at the end
  begin dup if 2dup last-char bl = else false then while 1- repeat ;

\ Constants that count up from a number: "0 enum: north east south west"
: more-names? ( -- flag ) \ on this line, before a comment
  source drop >in @ + 1- c@ bl < if false exit then        \ a name takes the line end with it
  begin source >in @ /string dup if over c@ bl = else false then while 2drop 1 >in +! repeat
  if c@ dup bl > swap [char] \ <> and else drop false then ;
: enum: ( n "names" -- ) begin more-names? while dup constant 1+ repeat drop ;

: first-of ( text length char -- n ) \ where it is, or the length
  over >r scan nip r> swap - ;
\ Cuts a text at the first CHAR, which is then in neither part. Without one, nothing is left.
: split { text length char -- rest length first length }
  text length char scan                  \ from CHAR on
  text length 2 pick -  2swap dup if 1 /string then  2swap ;

\ These make a text longer that has its length in front, like PLACE-TEXT.
: append-text ( text length address -- )
  dup >r count + swap  dup r@ c@ + r> c!  move ;
: append-char ( char address -- ) dup >r count + c!  r@ c@ 1+ r> c! ;

: value   constant ;
\ These also change the named values of a definition, whose place is not known before it runs.
: local?  ( "name" -- place true | false ) \ reads the name only if it is one of these
  >in @ parse-name find-local dup if nip true else drop >in ! false then ;
: to      ( n "name" -- )
  local? if postpone (to-local) , exit then
  ' >body state @ if postpone literal postpone ! else ! then ; immediate
: +to     ( n "name" -- )
  local? if postpone (+to-local) , exit then
  ' >body state @ if postpone literal postpone +! else +! then ; immediate

\ Output

: hex     16 base ! ;
: decimal 10 base ! ;
: space   bl emit ;
: spaces  0 max 0 ?do space loop ;
: ."      state @ if postpone s" postpone type
          else [char] " parse type then ; immediate
: .(      [char] ) parse type ; immediate

\ Reports an error if the flag is true.
: abort"  postpone if postpone s" postpone error postpone then
          ; immediate compile-only

\ Graphics. Colours are $rrggbb.

: pixel   ( colour x y -- ) 1 1 box ;
