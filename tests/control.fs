\ Control structures. They compile jumps, so each test is a word that uses them.

\ IF, ELSE, THEN
: sign dup 0< if drop -1 else 0> if 1 else 0 then then ;
T{ -5 sign 0 sign 9 sign -> -1 0 1 }T

\ Counted loops. DO runs at least once. ?DO does nothing if there is nothing to count.
: sum 0 swap 1+ 0 ?do i + loop ;
T{ 10 sum 0 sum -> 55 0 }T
: none 0 0 ?do i loop ;
T{ none -> }T

\ +LOOP ends when it crosses the limit, in both directions.
: down 0 10 do i -5 +loop ;
T{ down -> 10 5 0 }T
: up 10 0 do i 4 +loop ;
T{ up -> 0 4 8 }T

\ Loops inside loops, and leaving them early
: nested 2 0 do 2 0 do j 10 * i + loop loop ;
T{ nested -> 0 1 10 11 }T
: find-7 100 0 do i 7 = if i leave then i 50 = if 99 leave then loop ;
T{ find-7 -> 7 }T
: early 10 0 do i 3 = if i unloop exit then loop 99 ;
T{ early -> 3 }T

\ BEGIN with WHILE and with UNTIL
: gcd begin ?dup while tuck mod repeat ;
T{ 48 36 gcd -> 12 }T
: count-up 0 begin 1+ dup 5 = until ;
T{ count-up -> 5 }T

\ CASE, with and without a match
: name case 1 of 10 endof 2 of 20 endof 30 swap endcase ;
T{ 1 name 2 name 3 name -> 10 20 30 }T

\ A word that calls itself
: factorial dup 1 > if dup 1- recurse * then ;
T{ 20 factorial -> 2432902008176640000 }T
