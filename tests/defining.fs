\ Words that define words, words that compile, and memory.

\ CREATE and DOES> make new kinds of words.
: array create cells allot does> swap cells + ;
5 array squares
: fill-squares 5 0 do i dup * i squares ! loop ;
fill-squares
T{ 4 squares @ 2 squares @ -> 16 4 }T

\ TO and +TO work the same in a definition and outside of one.
5 value v
: set-v to v ;
T{ v 6 to v v 7 set-v v 1 +to v v -> 5 6 7 8 }T

\ Words that run while others are compiled
: unless postpone 0= postpone if ; immediate
: test-unless unless 1 else 2 then ;
T{ 0 test-unless 1 test-unless -> 1 2 }T
: star [char] * ; : seven [ 3 4 + ] literal ; : tick-dup ['] dup ;
T{ star seven 9 tick-dup execute 9 ' dup execute -> 42 7 9 9 9 9 }T

\ Text in a definition, and text as code
: greeting s" hello" ;
T{ greeting nip greeting drop c@ -> 5 104 }T
T{ s" 2 3 +" evaluate -> 5 }T

\ Memory in the dictionary, in units of several sizes
create bytes 1 c, 2 c, 3 c, align
T{ bytes 1+ c@ bytes w@ -> 2 $201 }T
create area 16 allot
T{ area 16 $ab fill area l@ area 8 + @ -> $abababab $-5454545454545455 }T
T{ bytes area 3 move area 2 + c@ -> 3 }T
T{ 3 area ! 4 area +! area @ -> 7 }T

\ Definitions over several lines, with both kinds of comments
: multi ( a comment )
  1 2 \ another comment
  + ;
T{ multi -> 3 }T

\ DEPTH counts what lies below, too.
T{ 1 2 depth -> 1 2 start @ 2 + }T
