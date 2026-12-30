\ Typed into the prompt by "make test". Each T{ code -> results }T compares the
\ stack that the code leaves with the results.
variable failures  variable tests  variable start  variable got  create saved 256 allot
: T{ depth start ! 1 tests +! ;
: -> depth start @ - got ! got @ 0 ?do saved i cells + ! loop ;
: failed 1 failures +! cr ." wrong result in test " tests @ . ;
: }T depth start @ - got @ <> if failed else true got @ 0 ?do swap saved i cells + @ = and loop 0= if failed then then begin depth start @ > while drop repeat ;

\ The second test, after a restart, loads these words from the disk.
save tester
new

\ Stack and arithmetic
T{ 1 2 swap -> 2 1 }T
T{ 1 2 over -> 1 2 1 }T
T{ 1 2 3 rot -> 2 3 1 }T
T{ 1 2 3 -rot -> 3 1 2 }T
T{ 1 2 nip -> 2 }T
T{ 1 2 tuck -> 2 1 2 }T
T{ 1 2 3 4 2swap -> 3 4 1 2 }T
T{ 1 2 3 4 2over -> 1 2 3 4 1 2 }T
T{ 5 6 7 2 pick -> 5 6 7 5 }T
T{ 0 ?dup 5 ?dup -> 0 5 5 }T
T{ 7 -3 + 7 -3 - 7 -3 * -> 4 10 -21 }T
T{ -7 2 / -7 2 mod 17 5 /mod -> -3 -1 2 3 }T
T{ 4000000000000000000 6 8 */ -> 3000000000000000000 }T
T{ 7 10 4 */mod -> 2 17 }T
T{ -5 abs 3 9 min 3 9 max -> 5 3 9 }T
T{ 1 63 lshift 1 64 lshift -1 63 rshift -8 2/ -> $-8000000000000000 0 1 -4 }T
T{ 12 10 and 12 10 or 12 10 xor 0 invert -> 8 14 6 -1 }T
T{ 1 2 < 2 1 < 1 2 > -1 1 u< 3 3 = 3 3 <> -> true false false false true false }T
T{ 5 1 10 within 10 1 10 within 1 1 10 within -> true false true }T
T{ $ff %101 #12 $-1 'A' -> 255 5 12 -1 65 }T
T{ hex ff decimal -> 255 }T

\ Control structures
: sign dup 0< if drop -1 else 0> if 1 else 0 then then ;
T{ -5 sign 0 sign 9 sign -> -1 0 1 }T
: sum 0 swap 1+ 0 ?do i + loop ;
T{ 10 sum 0 sum -> 55 0 }T
: none 0 0 ?do i loop ;
T{ none -> }T
: down 0 10 do i -5 +loop ;
T{ down -> 10 5 0 }T
: up 10 0 do i 4 +loop ;
T{ up -> 0 4 8 }T
: nested 2 0 do 2 0 do j 10 * i + loop loop ;
T{ nested -> 0 1 10 11 }T
: find-7 100 0 do i 7 = if i leave then i 50 = if 99 leave then loop ;
T{ find-7 -> 7 }T
: early 10 0 do i 3 = if i unloop exit then loop 99 ;
T{ early -> 3 }T
: gcd begin ?dup while tuck mod repeat ;
T{ 48 36 gcd -> 12 }T
: count-up 0 begin 1+ dup 5 = until ;
T{ count-up -> 5 }T
: name case 1 of 10 endof 2 of 20 endof 30 swap endcase ;
T{ 1 name 2 name 3 name -> 10 20 30 }T
: factorial dup 1 > if dup 1- recurse * then ;
T{ 20 factorial -> 2432902008176640000 }T

\ Defining words, compiling, memory and strings
: array create cells allot does> swap cells + ;
5 array squares
: fill-squares 5 0 do i dup * i squares ! loop ;
fill-squares
T{ 4 squares @ 2 squares @ -> 16 4 }T
5 value v
: set-v to v ;
T{ v 6 to v v 7 set-v v 1 +to v v -> 5 6 7 8 }T
: unless postpone 0= postpone if ; immediate
: test-unless unless 1 else 2 then ;
T{ 0 test-unless 1 test-unless -> 1 2 }T
: star [char] * ; : seven [ 3 4 + ] literal ; : tick-dup ['] dup ;
T{ star seven 9 tick-dup execute 9 ' dup execute -> 42 7 9 9 9 9 }T
: greeting s" hello" ;
T{ greeting nip greeting drop c@ -> 5 104 }T
T{ s" 2 3 +" evaluate -> 5 }T
create bytes 1 c, 2 c, 3 c, align
T{ bytes 1+ c@ bytes w@ -> 2 $201 }T
create area 16 allot
T{ area 16 $ab fill area l@ area 8 + @ -> $abababab $-5454545454545455 }T
T{ bytes area 3 move area 2 + c@ -> 3 }T
T{ 3 area ! 4 area +! area @ -> 7 }T
: multi ( a comment )
  1 2 \ another comment
  + ;
T{ multi -> 3 }T
T{ 1 2 depth -> 1 2 start @ 2 + }T

\ Errors
: thrower 5 throw ;
: deep ['] thrower catch 1+ throw ;
T{ ' thrower catch ' deep catch 7 0 throw -> 5 6 7 }T
T{ 1 2 ' + catch -> 3 0 }T
: bad-address 0 @ ;
T{ ' bad-address catch -> -1 }T
\ expect: error: cannot access address $0
: underflow begin drop again ;
T{ ' underflow catch depth start @ - -> -1 1 }T
\ expect: error: stack underflow
: runaway recurse 1 ;
: once 4 3 do i loop ;
T{ ' runaway catch once -> -1 3 }T
\ expect: error: return stack overflow
T{ s" nonsense5" ' evaluate catch nip nip -> -1 }T
\ expect: error: nonsense5 is not defined
5 throw
\ expect: error: nothing caught 5

\ The system
T{ uptime 100 ms uptime swap - 100 120 within -> true }T
T{ pages-free 3 pages dup 0= swap 3 free-pages swap pages-free = -> false true }T
T{ $ff0000 5 6 pixel screen 6 screen-stride * 5 + 4 * + l@ -> $ff0000 }T
T{ $ff0000 900 700 pixel page screen 700 screen-stride * 900 + 4 * + l@ $ff0000 = -> false }T
T{ 1 -1 0 pixel 1 0 screen-height pixel -> }T

\ Graphics. "at" reads a pixel of the screen.
: at screen-stride * + 4 * screen + l@ ;
T{ -1234 n>text swap c@ -> 5 45 }T
T{ $123456 -10 -10 20 20 box 9 9 at 10 9 at $123456 = -> $123456 false }T
T{ $123456 100 500 110 505 line 100 500 at 110 505 at 104 502 at -> $123456 $123456 $123456 }T
T{ $123456 100 520 100 520 line 100 520 at 101 520 at $123456 = -> $123456 false }T
T{ $abcdef 300 500 20 10 frame 300 500 at 319 509 at 310 505 at $abcdef = -> $abcdef $abcdef false }T
true canvas
T{ $654321 900 700 pixel 900 700 at $654321 = show 900 700 at -> false $654321 }T
\ Pretend that the mouse was pressed at one place and is now at another.
: mouse! to mouse-y to mouse-x to press-y to press-x ;
: click mouse! true to mouse-released s" b" 100 100 50 30 button false to mouse-released ;
T{ 110 110 120 120 click 10 10 120 120 click 110 110 10 10 click -> true false false }T
variable setting
: toggle 105 105 105 105 mouse! true to mouse-released s" c" setting 100 100 checkbox false to mouse-released setting @ ;
T{ toggle toggle -> true false }T
: slide 110 110 rot 110 mouse! true to mouse-down setting 100 100 100 101 slider false to mouse-down setting @ ;
T{ 150 slide 0 slide 999 slide -> 50 0 100 }T
: scroll 110 110 rot 110 swap mouse! true to mouse-down setting 100 20 100 100 200 scrollbar false to mouse-down setting @ ;
T{ 200 scroll 0 scroll 999 scroll -> 40 0 80 }T
100 100 200 100 window: w
: press-title 150 110 150 110 mouse! true to mouse-down true to mouse-pressed w drag-window false to mouse-pressed ;
: drag-to to mouse-y to mouse-x w drag-window false to mouse-down w drag-window ;
T{ press-title 170 140 drag-to w @ w cell+ @ -> 120 130 }T
T{ 500 500 drag-to w @ -> 120 }T
10 field: f
: type-key f to field edit-field ;
T{ char a type-key char b type-key char c type-key char d type-key f field-text nip -> 4 }T
T{ key-left type-key key-backspace type-key char X type-key f field-text swap l@ -> 4 $64586261 }T
T{ key-home type-key key-delete type-key key-end type-key f field-text nip field-cursor @ -> 3 3 }T
T{ s" 0123456789abc" f set-field f field-text nip key-home type-key char ! type-key f field-text nip -> 10 10 }T
T{ key-clear type-key f field-text nip -> 0 }T
\ Only the window on top reacts to the mouse.
T{ 110 110 110 110 w to top-window click 0 to top-window -> false }T
false canvas page

\ The interpreter window. What follows is typed into its text field.
variable frames
new
gui
\ In the window now.
6 7 * .
\ expect: 6 7 * . 42  ok
: twice
  2 * ;
\ expect:   2 * ;  ok
21 twice
.
\ expect: . 42  ok
drop
\ expect: error: stack underflow
0 @
\ expect: error: cannot access address $0
: counter 1 frames +! ;  ' counter open-window
100 ms
: faulty 1 0 / ;  ' faulty open-window
\ expect: error: divide error
\ expect: That window has been closed.
100 ms
T{ app-count frames @ 0> ' faulty opened? -> 2 true false }T
gui
\ expect: gui The GUI is already running.
new
: from-window 77 ;
save window-file
T{ program-changed? -> false }T
close-ui
T{ canvas? ui-running depth start @ - -> false false 2 }T

\ Files
: text$ s" The quick brown fox" ;
T{ text$ s" fox" write-file s" FOX" read-file 2dup text$ text= -rot free-file -> true }T
T{ s" " s" empty" write-file s" empty" read-file dup -rot free-file -> 0 }T
\ A file larger than the buffer of the disk driver, and not a round number.
create big 200003 allot
: fill-big 200003 0 do i 7 * i 8 rshift xor big i + c! loop ; fill-big
T{ big 200003 s" big" write-file s" big" read-file 2dup big 200003 text= -rot free-file -> true }T
\ Replacing a file, and using the space of deleted ones again. The disk has room
\ for five of these.
: replace 10 0 do i big ! big 200003 s" big" write-file loop ; replace
T{ s" big" read-file over @ -rot free-file -> 9 }T
T{ big 200003 s" big5" write-file big 200003 s" big2" write-file big 200003 s" big3" write-file big 200003 s" big4" write-file s" big4" file-exists? -> true }T
big 200003 s" big6" write-file
\ expect: error: the disk is full
T{ s" big6" file-exists? s" big" file-exists? -> false true }T
delete big2
delete big3
delete big4
delete big5
T{ s" big3" file-exists? -> false }T
view missing
\ expect: error: there is no file of that name
text$ s" " write-file
\ expect: error: a file needs a name of 1 to 47 characters
: many 200 0 do s" x" i n>text write-file loop ; many
\ expect: error: there are too many files
: clean 200 0 do i n>text file-exists? if i n>text delete-file then loop ; clean
0 1 disk-size disk-read
\ expect: error: cannot read from the disk
\ Damage a file behind the back of the file system.
s" oops" s" bad" write-file
s" oopz" s" bad" existing entry-start l@ disk-write
view bad
\ expect: error: the file is damaged
delete bad

\ Saving a program keeps the lines that define something, and only those.
new
save nothing
\ expect: error: there is no program to save
variable apples
5 apples !
: basket ( -- n )
  \ a comment
  apples @ 2 *
  ;
: wrong 1
  nonsense6 ;
\ expect: error: nonsense6 is not defined
2 basket . drop
: now! 7 ;
immediate
T{ basket -> 10 }T
save fruit
: expected s" variable apples: basket ( -- n )  \ a comment  apples @ 2 *  ;: now! 7 ;immediate" ;
: without-newlines 0 -rot over + swap ?do i c@ 10 <> if i c@ over big + c! 1+ then loop big swap ;
T{ s" fruit" read-file 2dup without-newlines expected text= -rot free-file -> true }T
new
: other ;
save fruit
\ expect: error: that file exists already; load or delete it first
new
load fruit
: more basket 1+ ;
save
s" 3 constant three" s" startup" write-file
: self s" load self" ; self s" self" write-file

\ The editor
: keys over + swap ?do i c@ ed-key loop ;
s" notes" ed-open
s" : two" keys key-enter ed-key s" 2 ;" keys
T{ ed-lines ed-cursor ed-changed -> 2 9 true }T
key-up ed-key key-home ed-key char X ed-key key-delete ed-key
T{ ed-text ed-length s" X two" text= ed-text 5 s" X two" text= -> false true }T
key-backspace ed-key char : ed-key
\ Moving over a short line keeps the column.
key-end ed-key key-down ed-key
T{ cursor-line cursor-column -> 1 3 }T
key-up ed-key
T{ cursor-line cursor-column -> 0 5 }T
s" other" ed-open
\ expect: error: the editor has unsaved changes; save or discard them
ed-store
T{ ed-changed s" notes" read-file 2dup + 1- c@ -rot free-file -> false 10 }T
T{ ed-evaluate two -> 2 }T
\ Neither the editor nor SAVE may overwrite what the other wrote.
new
load notes
key-end ed-key char ! ed-key ed-store
: three 3 ;
save
\ expect: error: that file was changed elsewhere; use another name
save notes2
char ! ed-key
s" from elsewhere" s" notes" write-file
ed-store
\ expect: error: the file was changed elsewhere; try edit-as
discard
T{ ed-text ed-length s" from elsewhere" text= ed-changed -> true false }T
\ An error moves the cursor to its place in the text.
key-end ed-key key-enter ed-key s" 1 drop missing 2" keys
ed-evaluate
\ expect: error: from is not defined
show-error
T{ cursor-line cursor-column -> 0 4 }T
\ Stopping is possible only the second time if something is not saved.
: unsaved ;
shutdown
\ expect: Not saved yet:
\ expect:   what you defined at the prompt (use save, or new to drop it)
\ expect:   the text in the editor, notes
discard
new
T{ program-changed? ed-changed may-stop? -> false false true }T

\ Mistakes must be reported and must leave a working prompt.
drop
\ expect: error: stack underflow
: forever begin 1 again ; forever
\ expect: error: stack overflow
: endless recurse 1 ; endless
\ expect: error: return stack overflow
: unbalanced r> r> r> r> ; unbalanced
\ expect: error: return stack underflow
0 @
\ expect: error: cannot access address $0
1 0 /
\ expect: error: divide error
-1 execute
\ expect: error: cannot access address $7
nonsense
\ expect: error: nonsense is not defined
if
\ expect: error: if only works inside a definition
: open if ;
\ expect: error: unfinished IF, DO, BEGIN or similar in this definition
open
\ expect: error: open is not defined
: broken nonsense2 ;
\ expect: error: nonsense2 is not defined
: again-and-again s" again-and-again" evaluate ; again-and-again
\ expect: error: kernel stack overflow
$200000 5000000 allot allot
1 allot 100000000 allot
\ expect: error: dictionary full
0 1 free-pages
\ expect: error: those pages are not allocated
99 base ! 1 .
\ expect: error: BASE must be from 2 to 36; it is now 10
true canvas nonsense4
\ expect: error: nonsense4 is not defined
] nonsense3
\ expect: error: nonsense3 is not defined
T{ 20 factorial -> 2432902008176640000 }T
T{ depth start @ - state @ -> 0 0 }T

\ Output
cr -42 . 42 5 .r -1 1 .r space hex 255 decimal . 1 2 .s 2drop
\ expect: -42    42-1 597 <2> 1 2  ok
: report cr failures @ if failures @ . ." TESTS FAILED" else tests @ . ." tests passed" then cr ; report
