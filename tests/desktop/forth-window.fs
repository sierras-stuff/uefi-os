\ The output in the Forth window: selecting with the mouse, and copying. Its words run here in the kernel, with a simulated
\ mouse. The end is about the real window and the real keys.
new
include libraries/selection/main.fs
include applications/programming/forth/forth.fs
default-words
selection-words internals current-wordlist forth constant selection-list
forth-window-words internals current-wordlist forth constant window-list
: look-at-window definition-changes @ look-inside selection-list enter-wordlist window-list enter-wordlist definition-changes ! ;
look-at-window

\ What these words print goes to the output, and nothing else does, as this is the text prompt.
: printed ( xt -- ) true capture catch false capture throw ;
: lines ( text length -- text length ) 2dup bounds ?do i c@ [char] | = if 10 i c! then loop ;
: digits ( n -- ) 0 ?do i 10 mod 0 .r loop ;
: first-lines ( -- ) page ." one two" cr ." three" cr cr ." four" cr ;
' first-lines printed
T{ transcript-lines 0 transcript nip 1 transcript s" four" text= 3 transcript s" three" text= -> 5 0 true true }T

\ Every line has a number of its own, also after everything was cleared.
transcript-newest constant old-newest
' cr printed
T{ transcript-newest old-newest - -> 1 }T
' first-lines printed
T{ transcript-newest old-newest - transcript-lines -> 6 5 }T
T{ transcript-range transcript-newest = swap transcript-newest 4 - = -> true true }T
\ A line that is too long goes on in the next one. One that just fits does not.
: long-lines ( -- ) 150 digits cr 64 digits cr ." end" ;
' long-lines printed
T{ 0 transcript-continues? 1 transcript-continues? 2 transcript-continues? 3 transcript-continues? 4 transcript-continues? -> false false false true true }T
T{ 600 transcript-continues? 600 transcript nip -> false 0 }T

\ Selecting. The newest line is the last of the 20 in the window.
true canvas
: mouse! ( x y -- ) origin-y + to mouse-y origin-x + to mouse-x ;
: frame ( -- ) update-output  select-output ;
: press-at ( column row -- )
  line-height * 22 + swap char-size * 18 + swap mouse!
  mouse-x to press-x mouse-y to press-y  forth-frame dup to current-window dup to top-window to press-window
  true to mouse-down  true to mouse-pressed  frame  false to mouse-pressed ;
: drag-to ( column row -- ) line-height * 22 + swap char-size * 18 + swap mouse!  frame ;
: let-go ( -- ) false to mouse-down  frame ;
: copied? ( text length -- flag ) clip-length if clipboard else here then clip-length text= ;
: clipped ( -- ) s" " clip!  update-output copy-output ;
100 to origin-x  60 to origin-y
' first-lines printed
T{ 2 15 press-at selected? let-go focus command = -> false true }T
T{ 2 15 press-at 5 15 drag-to let-go selected? clipped s" e t" copied? -> true true }T
\ In the other direction, over several lines, and over an empty one. The end of a line counts when the next one is selected.
T{ 4 18 press-at 4 15 drag-to let-go clipped s" two|three||four" lines copied? -> true }T
T{ 0 16 press-at 0 17 drag-to let-go clipped s" three|" lines copied? -> true }T
\ Behind the end of a line and above the first one, there is nothing more.
T{ 40 16 press-at 50 16 drag-to let-go clipped clip-length -> 0 }T
T{ 30 3 press-at 3 15 drag-to let-go clipped s" one" copied? -> true }T
\ A click without moving selects nothing, and then copying leaves the clipboard alone.
T{ 3 15 press-at let-go selected? copy-output s" one" copied? -> false true }T
\ What did not begin in the output does not select.
T{ 3 25 press-at 3 15 drag-to let-go selected? -> false }T

\ The selection stays with its text when more is printed, and ends when that is cleared.
2 15 press-at 5 16 drag-to let-go
: more ( -- ) 30 0 do ." more" cr loop ;
' more printed
T{ clipped s" e two|three" lines copied? -> true }T
' page printed
T{ update-output draw-output selected? -> false }T
\ Of a selection that is partly too old, the rest is copied. All lines are kept for 512 lines.
' first-lines printed  2 15 press-at 0 19 drag-to let-go
: many ( -- ) 508 0 do cr loop ;
' many printed
T{ transcript-lines clipped s" three||four|" lines copied? -> 512 true }T

\ A line that was too long is copied as one.
' page printed ' long-lines printed
: is-digits? ( address n -- flag ) true swap 0 ?do over i + c@ i 10 mod [char] 0 + = and loop nip ;
T{ 0 15 press-at 3 19 drag-to let-go clipped clip-length clipboard 150 is-digits? clipboard 151 + 64 is-digits? -> 219 true true }T
T{ clipboard 150 + c@ clipboard 215 + c@ clipboard 216 + 3 s" end" text= -> 10 10 true }T

\ Dragging above the output scrolls back, and below it forward.
' page printed ' many printed update-output
0 scrolled !
T{ 0 5 press-at 0 -3 drag-to scrolled @ 0 -3 drag-to scrolled @ -> 3 6 }T
T{ 0 22 drag-to scrolled @ 0 25 drag-to scrolled @ let-go -> 3 0 }T
\ The box is where the text is. With the selection in rows 2 and 3, these have other colours than row 5.
' page printed ' more printed
1 2 press-at 3 3 drag-to let-go
T{ 2 shown-row selected-part 3 shown-row selected-part 5 shown-row selected-part -> 1 5 0 3 0 0 }T
\ The whole window can be drawn like this.
T{ update-output draw-output depth start @ - -> 0 }T
select-nothing  no-window  0 to focus  0 to origin-x 0 to origin-y
false canvas page

\ In the real window. A word that runs in its process selects, as the mouse would. Then Ctrl-C is a key, and the line stays.
create order 200 allot
: at-window ( text length -- )
  s" selection-words internals forth-window-words internals " order place-text order append-text
  prompt-program last-window window-process { process }
  order count process mail 2 0 ['] evaluate process in-process ;
: select-line ( -- ) s" transcript-newest dup 1- 0 spot to select-from  1- 7 spot to select-to" at-window  200 ms ;
s" nothing" clip!
gui
\ The window has to be there first.
200 ms
\ Output begins behind what was typed, so the text needs a line of its own.
cr ." apricot" cr select-line
\ The key must not arrive before that is done, or it would stop it.
\ until: apricot
\ wait: 0.6
\ press: ctrl-c
clipboard clip-length type
\ expect: clipboard clip-length type apricot ok
\ After that line, nothing is selected. What was copied can be pasted into the next one.
s" 6 7 * ." clip!
\ press: ctrl-v

\ expect: 6 7 * . 42  ok
console

\ ---- Suggested lines, which the help window passes on. They wait in the field, and each Enter brings the next one.
look-inside forth-window-words internals
: in-field? ( text length -- flag ) command field-text text= ;
command clear-field
create lines-to-try 100 allot  s" : twice" lines-to-try place-text  10 lines-to-try append-char  10 lines-to-try append-char
s" dup + ;" lines-to-try append-text  10 lines-to-try append-char  s" 4 twice ." lines-to-try append-text
lines-to-try count suggest-lines
T{ s" : twice" in-field? focus command = -> true true }T
\ Entering it as it is, without running it here
: entered ( -- ) enter-command 0 job ! ;
entered T{ s" dup + ;" in-field? -> true }T
entered T{ s" 4 twice ." in-field? -> true }T
entered T{ s" " in-field? -> true }T
entered T{ s" " in-field? -> true }T
\ After a change, no more lines follow.
lines-to-try count suggest-lines  s" : three-times" command set-field
entered T{ s" " in-field? -> true }T
\ What is no character becomes a blank.
create odd-text 3 c, char a c, 9 c, char b c,
odd-text count suggest-lines T{ s" a b" in-field? -> true }T
command clear-field 0 to focus
\ The whole way: another application passes the lines on, and Enter runs them in the real window.
gui
200 ms
lines-to-try count s" Forth" open-with
\ until: lines-to-try count s" Forth" open-with  ok
\ wait: 0.5



console
\ expect: 4 twice . 8  ok

\ ---- The size of the window decides how many rows it shows, and how long they are.
look-inside forth-window-words internals
true canvas
: size-to ( columns rows -- ) \ with everything else that a frame does before drawing
  line-height * 104 + forth-frame window-height !  text-width 56 + forth-frame window-width !
  20 forth-frame window-x !  60 forth-frame window-y !  fit-forth ;
: shows? ( text length n -- flag ) shown-row dup 0< if drop 0= nip else row-text text= then ;
: numbers ( -- ) page 70 0 do i . cr loop ;
' numbers printed
0 scrolled !
T{ 64 30 size-to visible-lines row-count s" 41 " 0 shows? s" 69 " 28 shows? s" " 29 shows? -> 30 71 true true true }T
T{ draw-output depth start @ - -> 0 }T
3 scrolled !
T{ s" 38 " 0 shows? s" 67 " 29 shows? -> true true }T
\ The smallest window has a few lines left.
T{ 10 1 size-to output-columns visible-lines -> 26 7 }T

\ A narrow window breaks lines again, and a wide one joins what the transcript has divided.
: two-lines ( -- ) page 150 digits cr ." end" ;
: digits-from ( first n -- text length ) { first n } n 0 ?do first i + 10 mod [char] 0 + order i + c! loop order n ;
' two-lines printed
T{ 64 20 size-to row-count 0 64 digits-from 16 shows? 64 64 digits-from 17 shows? 128 22 digits-from 18 shows? s" end" 19 shows? -> 4 true true true true }T
T{ 40 20 size-to row-count 40 40 digits-from 16 shows? 120 30 digits-from 18 shows? s" end" 19 shows? -> 5 true true true }T
T{ 70 20 size-to row-count 0 70 digits-from 16 shows? 70 70 digits-from 17 shows? 140 10 digits-from 18 shows? -> 4 true true true }T
\ A line of exactly the width takes one row, and an empty one, too.
: exact-lines ( -- ) page 40 digits cr cr 80 digits cr 128 digits cr ;
' exact-lines printed
T{ 40 20 size-to row-count 64 20 size-to row-count -> 9 7 }T
\ Words stay whole. The blank after a word that just fits is still in the row, and a word that is too long is divided.
: fives ( n -- ) 0 ?do ." four " loop ;
: word-lines ( -- ) page ."   " 50 digits cr 10 fives ." last" cr 9 fives ." x" cr ;
' word-lines printed
T{ 45 20 size-to row-count s" four four four four four four four four four " 15 shows? s" four last" 16 shows? s" x" 18 shows? -> 7 true true true }T
\ The newest line grows, and can get shorter.
: grow ( -- ) ." abcd" ;  : shrink ( -- ) erase-char ;
' grow printed
T{ update-output s" abcd" 19 shows? ' shrink printed update-output s" abc" 19 shows? -> true true }T
\ All the text is there at any width, also when lines are gone.
: many-lengths ( -- ) 700 0 do i 7 * 200 mod digits cr loop ;
' many-lengths printed
: all-length ( -- n ) 0 last-piece 1+ first-piece do i piece piece-length @ + loop ;
: rows-length ( -- n ) 0 row-count 0 do i nth-row row-length @ + loop ;
: rows-right? { | at -- flag } \ Each row begins with what follows the one before, and only the last one of a line is short.
  row-count 1 do
    i 1- nth-row row-ends? @ 0= if
      i 1- nth-row row-length @ output-columns <> if false exit then
      i 1- row-text last-char [char] 0 - 1+ 10 mod  i row-text drop c@ [char] 0 - <> if false exit then
    then
  loop true ;
: complete? ( columns -- flag ) 20 size-to  rows-length all-length =  rows-right? and ;
T{ 26 complete? 40 complete? 63 complete? 64 complete? 65 complete? 76 complete? last-piece first-piece - -> true true true true true true 511 }T
\ With another width, the same text stays at the bottom.
64 20 size-to  100 scrolled !  19 shown-row nth-row row-spot @ value bottom-spot
: bottom-stays? ( -- flag ) 19 shown-row dup nth-row row-spot @ bottom-spot > 0= swap 1+ nth-row row-spot @ bottom-spot > and ;
T{ 30 20 size-to bottom-stays? 76 20 size-to bottom-stays? scrolled @ 0> -> true true true }T
0 scrolled !

\ A selection belongs to the text, so it is the same after the width has changed. What is copied has the lines as they were printed.
100 to origin-x  60 to origin-y
' two-lines printed  40 20 size-to
T{ 5 16 press-at 10 17 drag-to let-go clipped clip-length clipboard clip-length 5 45 digits-from text= -> 45 true }T
: selected-sum ( -- n ) 0 20 0 do i shown-row dup 0< if drop else selected-part swap - + then loop ;
T{ selected-sum 76 20 size-to selected-sum 30 20 size-to selected-sum -> 45 45 45 }T
T{ clipped clipboard clip-length 5 45 digits-from text= -> true }T
76 20 size-to
T{ 70 17 press-at 2 19 drag-to let-go clipped clip-length clipboard 80 70 80 digits-from text= clipboard 80 + 3 s" |en" lines text= -> 83 true true }T
select-nothing

\ Lists of words follow the width. The kernel gets it from the window.
T{ 40 20 size-to output-width 64 20 size-to output-width -> 40 64 }T
90 forth-frame window-x !  110 forth-frame window-y !
0 to origin-x  0 to origin-y
no-window  0 to focus  false canvas page
