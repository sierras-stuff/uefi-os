\ Drawing on the screen, directly and on a canvas that is shown later.

\ AT reads a pixel, to see what the words below have drawn. On a screen that is enlarged, it is one of several.
0 value sub-pixel
: at ( x y -- n ) screen-scale * sub-pixel + screen-stride *  swap screen-scale * sub-pixel + + 4 * screen + l@ ;

\ PIXEL ignores places that are not on the screen, and PAGE clears it. A pixel has the right size.
T{ $ff0000 5 6 pixel 5 6 at screen-scale 1- to sub-pixel 5 6 at 6 6 at $ff0000 = 0 to sub-pixel 4 6 at $ff0000 = -> $ff0000 $ff0000 false false }T
T{ $ff0000 900 700 pixel page 900 700 at $ff0000 = -> false }T
T{ 1 -1 0 pixel 1 0 screen-height pixel -> }T

\ Boxes, lines and frames are cut off at the edges of the screen, even if their
\ numbers are so large that adding them overflows.
T{ 0 0 10 1 1 box  $ff0000 1 63 lshift 10 -1 5 box  0 10 at -> 0 }T
T{ $123456 -10 -10 20 20 box 9 9 at 10 9 at $123456 = -> $123456 false }T
T{ $123456 100 500 110 505 line 100 500 at 110 505 at 104 502 at -> $123456 $123456 $123456 }T
T{ $123456 100 520 100 520 line 100 520 at 101 520 at $123456 = -> $123456 false }T
T{ $abcdef 300 500 20 10 frame 300 500 at 319 509 at 310 505 at $abcdef = -> $abcdef $abcdef false }T

\ Characters are 16 pixels wide and high, and are cut off in the same way. SAME-AS compares a part of
\ the screen with one that has all of the text. Bytes that are not printable look like a question mark.
: same-as { x y from-x from-y w h | same -- flag }
  true to same
  h 0 do w 0 do x i + y j + at  from-x i + from-y j + at  <> if false to same then loop loop same ;
s" Forth?" $ffcc00 100 600 draw-text  s" Forth?" $ffcc00 -7 600 draw-text
T{ 0 600 107 600 89 16 same-as -> true }T
s" Forth?" $ffcc00 screen-width 25 - screen-height 9 - draw-text
T{ screen-width 25 - screen-height 9 - 100 600 25 9 same-as -> true }T
create odd-text 200 c,  odd-text 1 $ffcc00 400 600 draw-text
T{ 400 600 180 600 16 16 same-as  400 600 164 600 16 16 same-as -> true false }T
\ The console prints at the top, so this line is on its own.
page s" Forth?" $ffcc00 500 -5 draw-text s" Forth?" $ffcc00 100 600 draw-text T{ 500 0 100 605 96 11 same-as -> true }T
T{ s" Forth?" $ffcc00 1 63 lshift 200 draw-text  s" Forth?" $ffcc00 1 63 lshift invert 200 draw-text -> }T
T{ odd-text 0 $ffcc00 5 5 draw-text  odd-text -1 $ffcc00 5 5 draw-text -> }T

\ On a canvas, nothing changes on the screen before SHOW.
true canvas
T{ $654321 900 700 pixel 900 700 at $654321 = show 900 700 at -> false $654321 }T
ui-words internals  0 to ui-key no-window  false canvas page

\ On a canvas, several processors draw the parts of a frame. The result has to be the same as straight
\ on the screen. Random boxes and texts also go over the edges, and the list of what has yet to be
\ drawn is full several times. ROWS-SEEN has a checksum of each row, for those without the mouse pointer.
0 value seed
: random ( n -- m ) seed 1103515245 * 12345 + $7fffffff and to seed  seed 16 rshift swap mod ;
: somewhere ( -- x y ) screen-width 200 + random 100 -  screen-height 200 + random 100 - ;
: any-colour ( -- n ) 4096 random 4096 * 4096 random + ;
create words-shown 64 allot  words-shown 64 char ~ fill  s" The quick {brown} fox?" words-shown swap move
: any-box ( n -- ) any-colour somewhere rot dup random swap random box ;
: any-text ( -- ) words-shown 60 random + 64 over words-shown - - random any-colour somewhere draw-text ;
: scene { n s | -- } s to seed $102030 0 0 screen-width screen-height box n 0 ?do 300 any-box any-text loop ;
: dots { n | -- } n 0 ?do any-colour somewhere pixel loop ;
2048 cells buffer: rows-seen
: one-row ( n -- n ) screen-stride 4 * * screen + screen-width screen-scale * 4 * checksum ;
: row-sum ( y -- n ) 0 screen-scale 0 do over screen-scale * i + one-row 31 * + loop nip ;
: no-pointer? { y | mouse-row -- flag } mouse drop nip to mouse-row  y mouse-row dup 18 + within 0= ;
: see-rows ( -- ) screen-height 0 do i row-sum i cells rows-seen + ! loop ;
: same-rows? { | same -- flag } true to same
  screen-height 0 do i no-pointer? if i row-sum i cells rows-seen + @ <> if false to same then then loop same ;
: both-ways { n s d | -- flag } n s scene d ['] dots draw-together see-rows  true canvas n s scene d dots show same-rows? false canvas ;
T{ 100 1 0 both-ways 300 2 10 both-ways 5 3 20000 both-ways 0 4 0 both-ways page -> true true true true }T
T{ true canvas 50 5 scene show 50 6 scene show false canvas 50 6 scene see-rows true canvas 50 6 scene show same-rows? false canvas page -> true }T

\ A text can change between DRAW-TEXT and SHOW, and an error in one leaves the list as it was.
: text-row ( -- n ) 605 row-sum ;
: draw-late ( flag -- ) $102030 0 0 screen-width screen-height box  words-shown 5 $ffcc00 100 600 draw-text if [char] X words-shown c! then ;
T{ false draw-late text-row true canvas true draw-late show text-row false canvas page char T words-shown c! = -> true }T
true canvas
$10 5 $ffcc00 100 600 draw-text
\ expect: error: cannot access address $10
T{ 100 7 0 both-ways page -> true }T

\ A frame does not wait for a processor that is busy with something else, or need its results.
variable told
code until-told .wait: cmp qword [told], 0 je .wait ret end-code
: several? ( -- flag ) processor-count 1 > ;
: with-busy ( -- flag ) 0 told !  several? if 5 1 ['] until-told 1 run-on then
  true canvas $123456 0 0 screen-width screen-height box show
  several? if 1 processor-working?  1 told !  1 processor-results 5 = and else true then ;
T{ with-busy 700 row-sum false canvas page $123456 0 700 screen-width 1 box 700 row-sum = page -> true true }T
\ Thousands of frames, to see that every strip is counted
: many-frames ( -- ) true canvas 1000 0 do i 0 0 screen-width 100 box show loop false canvas ;
many-frames
many-frames
T{ many-frames page -> }T

\ The driver of the screen is a server (drivers/graphics/graphics.fs). If it ends, the next frame starts it again, with
\ what was on the canvas. A few page tables can be different then.
driver-words internals system-words internals
: green-dot ( -- ) page true canvas $00ff00 300 300 pixel show ;
T{ green-dot graphics-driver stop-server $0000ff 301 300 pixel show 300 300 at 301 300 at false canvas page -> $00ff00 $0000ff }T
T{ page graphics-driver stop-server $00ff00 300 300 pixel 300 300 at page -> $00ff00 }T
: driver-ends ( -- ) graphics-driver stop-server green-dot false canvas ;
driver-ends  pages-free value free-before
T{ driver-ends driver-ends driver-ends free-before pages-free - abs 20 < page -> true }T
\ A process cannot use the screen itself, as only messages of the kernel count.
: ask-screen ( -- ) 1 1 here 0 graphics-draw graphics-driver ask-with ;
safely ask-screen
\ expect: error: this process cannot use the screen
: write-screen ( -- ) 0 screen l! ;
safely write-screen
\ expect some error
\ BOX and DRAW-TEXT work there. They do not wait until something is on the screen.
: three-boxes ( -- ) 3 0 do $00ff00 300 i 10 * 300 + 5 5 box loop  s" Forth?" $ffcc00 100 600 draw-text ;
: wait-for-screen ( -- ) 1 1 here 0 graphics-draw graphics-driver ask-with 2drop drop ;
page safely three-boxes
T{ wait-for-screen 302 302 at 302 322 at 305 322 at $00ff00 = -> $00ff00 $00ff00 false }T
s" Forth?" $ffcc00 400 600 draw-text
T{ 100 600 400 600 96 16 same-as -> true }T
page
\ DRAW-TOGETHER does the same as the word alone, with fewer messages, also in a process or after an error.
: row-of ( n y -- ) { n y } n 0 do $00ff00 i y pixel loop ;
T{ message-count 200 100 ' row-of draw-together message-count swap - 10 < 199 100 at 200 100 at $00ff00 = page -> true $00ff00 false }T
: fails-late ( -- ) $00ff00 300 300 pixel 5 throw ;
T{ ' fails-late ' draw-together catch nip 300 300 at $00ff00 301 300 pixel 301 300 at page -> 5 $00ff00 $00ff00 }T
: three-together ( -- ) ['] three-boxes draw-together ;
T{ ' three-together run-apart wait-for-screen 302 322 at page -> $00ff00 }T

\ Windows that the kernel draws. What the word draws is a picture at first, so it is not on the canvas before the word has ended. The
\ result has to be the same as straight on the screen, also if it is more than any of the lists can hold.
driver-words internals desktop-words internals
: pixels-wait? ( -- flag ) window-list?  area list-start @ window-list-start =  and ;
false value waited?
: two-things ( -- ) $00ff00 300 300 40 20 box  pixels-wait? to waited?  s" Forth?" $ffcc00 100 600 draw-text ;
: shown-window ( xt -- full? ) true canvas $102030 0 0 screen-width screen-height box  draw-window add-window-picture show ;
T{ ' two-things shown-window waited? window-list? 339 319 at 340 319 at $00ff00 = -> false true false $00ff00 false }T
false canvas page  s" Forth?" $ffcc00 400 600 draw-text  s" Forth?" $ffcc00 100 600 draw-text
T{ 100 600 400 600 96 16 same-as page -> true }T
: many-dots ( -- ) 21 to seed 40000 dots ;
: until-all ( xt -- n ) 0 begin over shown-window while 1+ repeat nip ;
\ The list grows several times, and each time a frame has only a part.
T{ ' many-dots until-all 0> ' many-dots until-all -> true 0 }T
: on-canvas ( -- ) false canvas true canvas  $102030 0 0 screen-width screen-height box many-dots show ;
T{ on-canvas see-rows  $123456 0 0 screen-width screen-height box show  ' many-dots shown-window same-rows? false canvas page -> false true }T

\ An error in the word leaves the canvas as it was, and the next window is drawn.
: fails-there ( -- ) two-things 5 throw ;
T{ ' fails-there ' shown-window catch nip window-list? show 300 300 at ' two-things shown-window drop 300 300 at -> 5 false $102030 $00ff00 }T

\ An image comes from the memory of the kernel. Others that are drawn later are above it.
create small-image 4 cells allot
: image-pixels ( -- ) 8 0 do $112233 i + colour>pixel small-image i 4 * + l! loop ;
: with-image ( -- ) small-image 4 300 300 4 2 draw-image  $00ff00 301 300 1 1 box ;
T{ image-pixels ' with-image shown-window 300 300 at 301 300 at 303 301 at 304 300 at -> false $112233 $00ff00 $11223a $102030 }T

\ A window can show an interface of its own, which needs the canvas. That reads a key, for which there is an empty line.
: once ( -- ) $0000ff 500 500 10 10 box close-ui ;
0 value seen-inside
: opens-ui ( -- ) two-things ['] once run-ui 500 500 at to seen-inside  $ff00ff 700 700 1 1 box ;
T{ ' opens-ui shown-window window-list? seen-inside 700 700 at 300 300 at -> false false $0000ff $ff00ff $00ff00 }T

ui-words internals  0 to ui-key no-window  false canvas page
