\ The output in the Forth window: selecting with the mouse, and copying. Its words run here in the kernel, with a simulated
\ mouse. The end is about the real window and the real keys.
new
include applications/forth/forth.fs
default-words
forth-window-words internals current-wordlist forth constant window-list
: look-at-window definition-changes @ look-inside window-list enter-wordlist definition-changes ! ;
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
\ A line that is too long goes on in the next one. One that just fits does not.
: long-lines ( -- ) 150 digits cr 64 digits cr ." end" ;
' long-lines printed
T{ 0 transcript-continues? 1 transcript-continues? 2 transcript-continues? 3 transcript-continues? 4 transcript-continues? -> false false false true true }T
T{ 600 transcript-continues? 600 transcript nip -> false 0 }T

\ Selecting. The newest line is the last of the 20 in the window.
true canvas
: mouse! ( x y -- ) origin-y + to mouse-y origin-x + to mouse-x ;
: frame ( -- ) transcript-newest to newest  select-output ;
: press-at ( column row -- )
  line-height * 22 + swap char-size * 18 + swap mouse!
  mouse-x to press-x mouse-y to press-y  forth-frame dup to current-window dup to top-window to press-window
  true to mouse-down  true to mouse-pressed  frame  false to mouse-pressed ;
: drag-to ( column row -- ) line-height * 22 + swap char-size * 18 + swap mouse!  frame ;
: let-go ( -- ) false to mouse-down  frame ;
: copied? ( text length -- flag ) clip-length if clipboard else here then clip-length text= ;
: clipped ( -- ) s" " clip!  copy-output ;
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
T{ draw-output selected? -> false }T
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
' page printed ' many printed
0 scrolled !
T{ 0 5 press-at 0 -3 drag-to scrolled @ 0 -3 drag-to scrolled @ -> 3 6 }T
T{ 0 22 drag-to scrolled @ 0 25 drag-to scrolled @ let-go -> 3 0 }T
\ The box is where the text is. With the selection in rows 2 and 3, these have other colours than row 5.
' page printed ' more printed
1 2 press-at 3 3 drag-to let-go
T{ 2 row-line 4 selected-part 3 row-line 4 selected-part 5 row-line 4 selected-part -> 1 5 0 3 0 0 }T
\ The whole window can be drawn like this.
T{ draw-output depth start @ - -> 0 }T
select-nothing  no-window  0 to focus  0 to origin-x 0 to origin-y
false canvas page

\ In the real window. A word that runs in its process selects, as the mouse would. Then Ctrl-C is a key, and the line stays.
create order 200 allot
: at-window ( text length -- )
  s" forth-window-words internals " order place-text order append-text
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

\ ---- The height of the window decides how many lines it shows. The kernel sends them in parts.
look-inside forth-window-words internals
true canvas
: numbers ( -- ) 70 0 do i . cr loop ;
' numbers printed
: row-output ( row -- text length ) output-part 2dup 10 first-of nip ;
forth-frame window-height @
30 line-height * 104 + forth-frame window-height !  60 forth-frame window-y !  fit-forth  0 scrolled !
T{ visible-lines 0 row-output s" 41 " text= 24 row-output s" 65 " text= 25 row-output s" 66 " text= 29 row-output nip -> 30 true true true 0 }T
T{ draw-output depth start @ - -> 0 }T
3 scrolled !
T{ 0 row-output s" 38 " text= 29 row-output s" 67 " text= -> true true }T
forth-frame window-height !  fit-forth  0 scrolled !
T{ visible-lines -> 20 }T
\ The smallest window has a few lines left.
10 forth-frame window-height !  fit-forth  T{ visible-lines -> 7 }T
20 line-height * 104 + forth-frame window-height !  fit-forth
no-window  0 to focus  false canvas page
