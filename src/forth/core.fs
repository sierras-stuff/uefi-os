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
\ A word that adds n. These are for the parts of a structure: "8 offset: list-end".
: offset: ( n "name" -- ) create , does> @ + ;

\ Characters and texts

: printable?  ( char -- flag ) bl 127 within ;
: lower-case? ( char -- flag ) [char] a [char] z 1+ within ;
: capital     ( char -- char ) dup lower-case? if 32 - then ;

: bounds    ( address length -- end address ) over + swap ;     \ for DO
: last-char ( text length -- char ) + 1- c@ ;
: /string   ( text length n -- text length ) tuck - >r + r> ;   \ without the first n
: -trailing ( text length -- text length ) \ without the blanks at the end
  begin dup if 2dup last-char bl = else false then while 1- repeat ;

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
