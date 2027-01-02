\ The Mandelbrot application: its numbers, single points, and the picture as one processor and as all calculate it.
new
include applications/graphics/mandelbrot/mandelbrot.fs
default-words
look-inside driver-words internals system-words internals mandelbrot-words internals

\ Colours go from one to the next in 64 steps, and start again.
T{ 0 colour 13 colour 63 colour -> $000764 $236dcb $05065e }T
\ On a screen with red in the lowest byte, the bytes change places.
: blue-part ( -- n ) $123456 colour>pixel  red-first if 16 rshift then 255 and ;
T{ blue-part -> $56 }T

\ POINT returns the number of steps for a place in hundredths, or -1 for one that is black.
create one-pixel 8 allot
: which-colour ( pixel -- n ) colour-count 0 do i 4 * palette + l@ over = if drop i unloop exit then loop drop -1 ;
: point { x y -- n } one-pixel 1 x hundredths y hundredths 0 60 calculate-row  one-pixel l@ which-colour ;
\ For c = 1, z is 0, 1 and 2. For 0.5, it is 0, 0.5, 0.75, 1.06, 1.63 and 3.15.
T{ 100 0 point 50 0 point 300 0 point 0 200 point -> 2 5 1 1 }T
\ These never leave: 0, then -1 and 0 in turn, and i, which reaches -1+i and -i in turn.
T{ 0 0 point -100 0 point 0 100 point 0 -100 point -> -1 -1 -1 -1 }T
\ The same with whole numbers in Forth, for a place where both parts matter
: times ( a b -- c ) 1 fraction-bits lshift */ ;
: steps { cx cy | x y xx yy -- n } 0 to x 0 to y
  60 0 do x x times to xx  y y times to yy  xx yy + 4 fraction-bits lshift >= if i unloop exit then
    x y times 2* cy + to y  xx yy - cx + to x loop -1 ;
: same-steps? ( x y -- flag ) 2dup point -rot hundredths swap hundredths swap steps = ;
: all-same? ( -- flag ) true 13 -13 do 6 -21 do i 10 * 3 + j 10 * 7 + same-steps? and loop loop ;
T{ all-same? -> true }T


\ The first picture has all of the set, from -2 to 0.5 and from -1.2 to 1.2, whatever the shape of the screen.
: right-end ( -- x ) image-left image-step image-width * + ;
: bottom-end ( -- y ) image-top image-step image-height * + ;
: has-all? ( -- flag )
  image-left -200 hundredths <  right-end 50 hundredths > and
  image-top -120 hundredths < and  bottom-end 120 hundredths > and ;
T{ 1280 800 measure-image has-all? 300 900 measure-image has-all? 900 300 measure-image has-all? -> true true true }T

\ All processors make the same picture as one, and in several frames the same as at once.
: make-image ( width height -- ) measure-image  image-width image-height * 4 * 4095 + 4096 / pages to image ;
200 150 make-image
: image-sum ( -- n ) image image-width image-height * 4 * checksum ;
: finish-image ( -- frames ) 0 begin rows-ready image-height < while continue-image 1+ repeat ;
: sum-with ( all? -- n ) to all-help  image 120000 erase  image-height 0 draw-rows  image-sum ;
T{ false sum-with true sum-with = -> true }T
image-sum constant right-sum
T{ image 120000 erase  start-image finish-image 0>  image-sum right-sum =  rows-ready -> true true 150 }T
\ The middle row goes through the set, and the picture is not all black.
: black-count ( -- n ) 0 image-width image-height * 0 do i 4 * image + l@ 0= if 1+ then loop ;
T{ black-count 3000 12000 within -> true }T

\ The place under the mouse stays there, and the picture stays within the first one.
: under-mouse ( -- x y ) image-x image-step * image-left +  image-y image-step * image-top + ;
: moves? { n | x y -- flag } \ after changing the size N times
  under-mouse to y to x  n abs 0 ?do n 0< if -1 else 1 then change-zoom loop
  under-mouse y = swap x = and 0= ;
0 to origin-x 0 to origin-y  131 to mouse-x 40 to mouse-y
T{ 3 moves? image-zoom rows-ready -> false 3 0 }T
T{ -3 moves? image-zoom image-left first-left = image-top first-top = -> false 0 true true }T
T{ 100 moves? image-zoom image-step 0> -> false 40 true }T
1 to mouse-x 0 to mouse-y
T{ -39 moves? drop image-zoom image-left first-left < right-end first-left first-step image-width * + > -> 1 false false }T
T{ -5 moves? drop image-zoom image-left first-left = image-top first-top = -> 0 true true }T

\ Keys, the button and the wheel, if they are for this window
: here ( -- ) mandelbrot-frame dup to focus dup to press-window dup to top-window to current-window ;
: with-key ( char -- ) to ui-key read-changes ;
here
T{ char + with-key char + with-key image-zoom char - with-key image-zoom ui-key -> 2 1 0 }T
T{ -1 to wheel read-changes image-zoom 1 to wheel read-changes 0 to wheel image-zoom -> 2 1 }T
T{ true to mouse-pressed read-changes false to mouse-pressed image-zoom -> 2 }T
T{ 160 to mouse-y true to mouse-pressed read-changes false to mouse-pressed image-zoom -> 2 }T
T{ 0 to focus char + with-key ui-key image-zoom here 0 to ui-key -> char + 2 }T
T{ finish-image drop char p with-key all-help rows-ready char p with-key all-help -> false 0 true }T
1234 to time-taken
T{ describe s" 1234 ms with " nip min s" 1234 ms with " text= -> true }T
no-window
image image-width image-height * 4 * 4095 + 4096 / free-pages  0 to image

\ The window in its process. After some frames, the canvas has the same picture as one that is calculated here.
true canvas
' begin-mandelbrot ' draw-mandelbrot open-prepared  mandelbrot-frame to focus
: host ( -- host ) ['] draw-mandelbrot own-host ;
: there ( xt -- n ) >body host host-process @ get-value ;
: next-frame ( -- )
  0 to top-window  begin-hosts host host-process @ wait-for-process  $123456 0 0 screen-width screen-height box  host show-host add-window-picture  paint-list ;
: all-frames ( -- ) begin next-frame  ['] rows-ready there ['] image-height there = until next-frame ;
all-frames
T{ screen-width 5 * 8 / -8 and screen-height 5 * 8 / measure-image  image-width image-height -> ' image-width there ' image-height there }T
create row-here 8192 allot
0 value wrong-rows
: frame-value ( n -- n ) cells mandelbrot-frame + host host-process @ get-value ;
: place ( y -- address ) 1 frame-value + title-height +  0 frame-value 1+ swap canvas-place ;
: check-row { y -- }
  row-here image-width image-left  y image-step * image-top +  image-step steps-limit calculate-row
  y place image-width 4 * checksum  row-here image-width 4 * checksum <> if 1 +to wrong-rows then ;
: check-rows ( -- n ) 0 to wrong-rows  image-height 0 do i check-row 7 +loop  wrong-rows ;
T{ check-rows -> 0 }T
' draw-mandelbrot close-window
no-window false canvas page
