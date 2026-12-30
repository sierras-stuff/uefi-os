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

\ Values with names. { takes them from the stack, and those after | begin as 0.
: named { a b c | sum -- n } a b - to sum  c +to sum  sum 10 * ;
T{ 1 9 4 7 named -> 1 120 }T
: no-names { -- } 5 ;  : only-new { | a b -- } a b 3 to b a b ;
T{ 1 no-names only-new -> 1 5 0 0 0 3 }T
\ Each call has its own, also after an error, and what they hide works outside.
: factorial { n -- n! } n 2 < if 1 exit then  n 1- recurse n * ;
: caught { n xt -- } n xt catch nip n ;
: throws { a -- } a throw ;
T{ 10 factorial 1 2 ' throws caught -> 3628800 1 2 2 }T
: hiding { dup v -- } v dup to v v ;
T{ 1 2 hiding v -> 2 1 8 }T
\ EXIT is possible inside of loops, and DOES> can have names of its own.
: find-seven { end -- n | -1 } end 0 ?do 3 0 do j 7 = if j exit then loop loop -1 ;
T{ 5 find-seven 100 find-seven -> -1 7 }T
: pair: { a b -- } create a , b , does> { n pair -- } pair n cells + @ ;
3 4 pair: pair34
T{ 0 pair34 1 pair34 -> 3 4 }T
\ Structures, tables, and constants that count up
structure
  c: part-c
  w: part-w
  5 bytes: part-bytes
  l: part-l  cell: part-cell
end-structure parts
T{ 100 part-c 100 part-w 100 part-bytes 100 part-l 100 part-cell parts -> 100 101 103 108 112 20 }T
3 parts table: things
T{ 1 things 0 things - 2 things part-cell @ -> 20 0 }T
7 2 things part-w w!
T{ 2 things part-w w@ 1 things part-cell @ -> 7 0 }T
0 value thing
: thing: dup ['] thing >body part-of: cell+ ;
structure thing: thing-a thing: thing-b end-structure thing-size
T{ 1000 to thing thing-a thing-b thing-size -> 1000 1008 16 }T
\ A text in pieces
T{ s" ab.c" char . split nip rot rot nip s" ab" char . split nip nip nip -> 2 1 2 }T
T{ s" ab" char . split 2drop nip s" a." char . split 2drop nip -> 0 0 }T

\ Mistakes
: twice { a } { b } ;
\ expect: error: this definition already has names
: inside if { a } then ;
\ expect: error: names have to come before IF, DO, BEGIN or similar, or after its end
: open-end { a b
\ expect: error: } is missing after the names
T{ 3 find-seven v -> -1 8 }T
\ ALONE ends with the definition, so it has to be outside of the values.
: too-late { a } alone a ;
\ expect: error: alone has to come before the names
system-words internals ' task-alone default-words constant alone-place
: times-alone this-task alone-place execute @ ;
: in-time alone { a } a 1+ times-alone ;
T{ 1 in-time times-alone -> 2 1 0 }T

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

\ Text of several lines: | stands for a line end, ^ for the carriage return of Windows, and
\ ~ for a quote. A \ without a comment must not take the next line with it.
: becomes ( address char -- ) swap c! ;
: lines ( text length -- text length )
  2dup over + swap ?do i c@ case
    [char] | of i 10 becomes endof  [char] ^ of i 13 becomes endof
    [char] ~ of i [char] " becomes endof
  endcase loop ;
T{ s" 1 \|2" lines evaluate -> 1 2 }T
T{ s" 1 \^|2 \^|^|3" lines evaluate -> 1 2 3 }T
T{ s" \|1 \||\|\|2 \" lines evaluate -> 1 2 }T
T{ s" 1 \ 9|2 \ |3 \  9^|4 \ 9" lines evaluate -> 1 2 3 4 }T
T{ s" : commented \|5 \^|6 ; \|commented" lines evaluate -> 5 6 }T
\ ENUM: stops at the end of the line, or at a comment.
T{ s" 4 enum: four five \ six|9 enum: nine|10" lines evaluate -> 10 }T
T{ five nine -> 5 9 }T
\ The same if another word runs it
: remark postpone \ ; immediate
T{ s" 1 remark|2 remark 9|3" lines evaluate -> 1 2 3 }T

\ Other words that read on do not care about line ends, and >IN counts every character.
T{ s" 1 (|9 ) 2 (|) 3" lines evaluate -> 1 2 3 }T
T{ s" s~|ab~ nip char ! parse|c|d! nip" lines evaluate -> 2 3 }T
T{ s" >in @|7 \|>in @" lines evaluate -> 6 7 15 }T

\ ERROR-PLACE is behind the word and the character after it.
: place-in ( text length -- n ) over >r ['] evaluate catch drop 2drop error-place r> - ;
T{ s" \|nonsense9 \|2" lines place-in -> 12 }T
\ expect: error: nonsense9 is not defined
T{ s" 1 drop \^|nonsense9|2" lines place-in -> 20 }T
\ expect: error: nonsense9 is not defined

\ DEPTH counts what lies below, too.
T{ 1 2 depth -> 1 2 start @ 2 + }T

\ Words for functions of the kernel. A result comes back as a number or a flag, and what C
\ takes as a bool has to be 0 or 1.
2 function: number-of-table acpi_find_table
2 test: taken-pages? pages_in_use
T{ s" APIC" drop 0 number-of-table 0<> -> true }T
T{ 2 pages dup 2 taken-pages?  over 2 free-pages  swap 2 taken-pages? -> true false }T
T{ 5 >bool 0 >bool true >bool -> 1 0 1 }T
T{ kernel' map_device  : of-map-device [kernel'] map_device ; of-map-device = -> true }T
kernel' no_such_name
\ expect: error: no_such_name is not in the kernel
