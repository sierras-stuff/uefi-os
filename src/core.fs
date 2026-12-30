\ The part of the Forth system that is written in Forth. forth.c provides the
\ rest and runs this file at startup.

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
\ target cells, starting at the variable LEAVES.

variable leaves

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
: ?       @ . ;
: count   ( address -- address+1 length ) dup 1+ swap c@ ;
: erase   0 fill ;
: buffer: ( size "name" -- ) create allot align ;

: value   constant ;
: to      ( n "name" -- )
  ' >body state @ if postpone literal postpone ! else ! then ; immediate
: +to     ( n "name" -- )
  ' >body state @ if postpone literal postpone +! else +! then ; immediate

\ Output

: hex     16 base ! ;
: decimal 10 base ! ;
: space   bl emit ;
: spaces  0 max 0 ?do space loop ;
: ."      state @ if postpone s" postpone type
          else [char] " parse type then ; immediate
: .(      [char] ) parse type ; immediate

: dump ( address length -- )
  base @ >r hex
  over + swap ?do
    cr i 0 u.r ." : "
    16 0 do i j + c@ dup 16 < if ." 0" then 0 u.r space loop
    16 0 do i j + c@ dup bl 127 within 0= if drop [char] . then emit loop
  16 +loop
  r> base ! ;

\ Graphics. Colours are $rrggbb on most displays.

: pixel ( colour x y -- )
  2dup screen-height u< swap screen-width u< and 0= if 2drop drop exit then
  screen-stride * + 4 * screen + l! ;

: box ( colour x y width height -- )
  0 ?do
    dup 0 ?do 3 pick 3 pick i + 3 pick j + pixel loop
  loop 2drop 2drop ;
