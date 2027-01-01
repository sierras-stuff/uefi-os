\ Applications in processes of their own: several at once, slow ones, those that hang or fail, and
\ what they may draw. Mouse and keys are put into the values that the desktop would set.
new
look-inside system-words internals driver-words internals
\ The kernel leaves the picture of a window, and ADD-WINDOW-PICTURE, a word of the desktop, puts it on the canvas.
first-process @ constant before
true canvas
: in-app ( address xt -- n ) find-host host-process @ get-value ;
: frame-of ( xt -- ) \ draws a frame with only this window, as the desktop does
  >r  top-so-far to top-window  0 to top-so-far  begin-hosts  r> find-host show-host add-window-picture follow-late
  false to mouse-pressed  false to mouse-released  0 to wheel ;
: mouse-to ( x y -- ) to mouse-y to mouse-x ;
: press ( -- ) true to mouse-down  true to mouse-pressed
  mouse-x to press-x  mouse-y to press-y  top-so-far to press-window ;
: release ( -- ) false to mouse-down  true to mouse-released ;

\ The variables that an application changes are those of its process. It is drawn from a picture, and
\ the window under the mouse is known to the kernel.
100 100 300 200 window: first-frame
variable presses
: first-app s" First" first-frame window  s" Add" 20 20 100 40 button if 1 presses +! then ;
' first-app new-app
150 180 mouse-to
' first-app frame-of
T{ ' first-app find-host host-length @ 0> top-so-far first-frame = current-window first-frame = -> true true true }T
press ' first-app frame-of  release ' first-app frame-of
T{ presses @ presses ' first-app in-app -> 0 1 }T
\ Dragging changes values of the kernel, and the place of the window in the process.
110 110 mouse-to ' first-app frame-of press ' first-app frame-of
T{ dragged first-frame = drag-x drag-y -> true 10 10 }T
160 130 mouse-to ' first-app frame-of release ' first-app frame-of
T{ dragged first-frame window-x @ first-frame ' first-app in-app -> 0 100 150 }T

\ One that takes long does not hold up the frame. It keeps its picture and its place under the mouse,
\ and afterwards gets the click that came meanwhile.
500 100 300 200 window: slow-frame
variable slow-presses  variable slow-frames
: slow-app s" Slow" slow-frame window  s" Add" 20 20 100 40 button if 1 slow-presses +! then
  1 slow-frames +!  slow-frames @ 2 = if uptime begin uptime over - 150 > until drop then ;
' slow-app new-app
550 180 mouse-to
' slow-app frame-of
: slow-host ( -- host ) ['] slow-app find-host ;
uptime ' slow-app frame-of uptime swap - 100 < .
\ expect: uptime ' slow-app frame-of uptime swap - 100 < . -1  ok
T{ slow-host host-late @ slow-host host-done? slow-host unresponsive? -> true false false }T
T{ slow-host host-length @ 0> top-so-far slow-frame = -> true true }T
press ' slow-app frame-of release ' slow-app frame-of
T{ slow-host host-pressed @ slow-host host-released @ -> true true }T
: until-done ( -- ) begin slow-host host-done? 0= while run-processes 1 ms repeat ;
0 to frames-due until-done run-processes
T{ frames-due -> 1 }T
' slow-app frame-of
T{ slow-host host-late @ slow-presses ' slow-app in-app -> 0 1 }T

\ What a late window returns must not undo a change that came later.
: sets-focus 77 to focus  slow-frames @ if uptime begin uptime over - 60 > until drop then 1 slow-frames +! ;
0 to focus ' sets-focus new-app
' sets-focus frame-of
T{ focus -> 77 }T
0 to focus  ' sets-focus frame-of  55 to focus
' sets-focus find-host host-process @ wait-for-process ' sets-focus find-host collect-host
T{ focus -> 55 }T
0 to focus

\ One that hangs is reported after a second. The x that the desktop draws closes it, and its process
\ ends, also in the middle of a loop.
100 400 300 200 window: hung-frame
variable hung-frames
: hung-app s" Hung" hung-frame window  1 hung-frames +!  hung-frames @ 1 > if begin again then ;
' hung-app new-app
: hung-host ( -- host ) ['] hung-app find-host ;
380 416 mouse-to  ' hung-app frame-of ' hung-app frame-of
T{ hung-host unresponsive? -> false }T
1050 ms ' hung-app frame-of ' hung-app frame-of
T{ hung-host unresponsive? closed -> true false }T
press ' hung-app frame-of  release ' hung-app frame-of
T{ closed ' hung-app may-close? -> true true }T
false to closed
hung-host host-process @ ' hung-app end-own process-exists? .
\ expect: hung-host host-process @ ' hung-app end-own process-exists? . 0  ok

\ An error in the process is one of the window.
: fails-app 1 0 / ;
' fails-app new-app
' fails-app frame-of
\ expect: error: divide error
' fails-app end-own

\ Pictures: too much is left out, and nothing can be drawn outside of the screen.
: endless-app 20000 0 do $ffffff 10 10 10 10 box s" text" $ffffff 0 0 draw-text loop ;
' endless-app new-app ' endless-app frame-of
\ On a slow computer, the first frame can go on without it. The second one has the picture.
' endless-app find-host host-process @ wait-for-process  ' endless-app frame-of
T{ ' endless-app find-host host-length @ dup 60000 > swap picture-bytes 2* <= -> true true }T
' endless-app end-own
create pad 64 allot
: try-picture ( x y width height -- flag )
  pad 28 + l! pad 24 + l! pad 16 + l! pad 12 + l!  32 pad l!  0 pad 8 + l!  pad 32 valid-picture? ;
T{ 0 0 screen-width screen-height try-picture  1 0 screen-width 1 try-picture -> true false }T
T{ 0 1 1 screen-height try-picture  -1 0 1 1 try-picture  0 0 1 -1 try-picture -> false false false }T
: try-size ( size length bytes -- flag ) >r pad 8 + l! pad l! pad r> valid-picture? ;
0 0 10 10 try-picture drop                \ leaves a box there that is right
T{ 32 8 32 try-size  32 9 32 try-size  40 9 32 try-size  0 0 32 try-size  33 1 40 try-size -> true false false false false }T
T{ 32 8 40 try-size  -8 8 32 try-size  32 -1 32 try-size  pad 0 valid-picture? -> false false false true }T
: wrong-app $ffffff 10 10 10 10 box  5000 picture-ends drop @ 24 + l! ;
' wrong-app new-app
' wrong-app frame-of
\ expect: error: a window has made no valid picture
' wrong-app end-own
\ Images: the kernel copies the pixels from the memory of the process while it draws the window. What would be
\ outside of the screen is left out. If the memory is gone, the window stays as it is without the image.
true canvas                              \ An error turns it off.
: on-canvas ( x y -- pixel ) canvas-place l@ ;
0 value image-memory  0 value image-x-place
: count-pixels ( -- ) 1200 0 do i 1+ image-memory i 4 * + l! loop ;
300 100 200 200 window: image-frame
: image-app s" Image" image-frame window
  image-memory 0= if 2 pages to image-memory count-pixels then
  image-memory 40 image-x-place 300 40 30 draw-image  $00ff00 300 310 1 1 box ;
: free-image ( -- ) image-memory 2 free-pages ;
' image-app new-app
: image-host ( -- host ) ['] image-app find-host ;
: image-value ( n xt -- ) >body image-host host-process @ send-value ;
: image-frame-now ( -- ) $123456 0 0 screen-width screen-height box  ['] image-app frame-of  paint-list ;
$123456 colour>pixel constant background
300 ' image-x-place image-value  image-frame-now
T{ 300 300 on-canvas 339 300 on-canvas 300 301 on-canvas 339 329 on-canvas 300 330 on-canvas -> 1 40 41 1200 background }T
\ What is drawn after it is above it.
T{ 300 310 on-canvas 301 310 on-canvas -> $00ff00 402 }T
-10 ' image-x-place image-value  image-frame-now
T{ 0 300 on-canvas 29 300 on-canvas 30 300 on-canvas 0 329 on-canvas -> 11 40 background 1171 }T
screen-width 10 - ' image-x-place image-value  image-frame-now
T{ screen-width 1- 300 on-canvas 0 301 on-canvas -> 10 background }T
0 0 ' free-image image-host host-process @ in-process
300 ' image-x-place image-value
$123456 0 0 screen-width screen-height box ' image-app frame-of paint-list
T{ 300 300 on-canvas image-host host-error @ closed -> background 0 false }T
' image-app end-own
\ The same word draws on the canvas without a process.
create two-rows 24 allot  : fill-rows 6 0 do i 1+ two-rows i 4 * + l! loop ;  fill-rows
T{ two-rows 3 -1 -1 3 2 draw-image  0 0 on-canvas 1 0 on-canvas -> 5 6 }T
T{ two-rows 3 5000 0 3 2 draw-image  two-rows 3 0 0 0 2 draw-image  0 0 on-canvas -> 5 }T
\ A picture cannot have an image that is too large, or a part of a command.
create image-pad image-bytes allot
: try-image ( x y width height size -- flag )
  image-pad command-size l!  image-pad command-height l!  image-pad command-width l!  image-pad command-y l!  image-pad command-x l!
  image-length image-pad command-length l!  image-pad image-bytes valid-picture? ;
T{ 0 0 screen-width screen-height image-bytes try-image  1 0 screen-width 1 image-bytes try-image -> true false }T
T{ 0 0 1 1 32 try-image  0 0 1 1 40 try-image  image-bytes image-pad command-size l! image-pad 32 valid-picture? -> false false false }T

T{ ' first-app end-own ' slow-app end-own ' sets-focus end-own first-process @ before = -> true }T
\ An application that wants signals can refuse to be closed.
variable agrees
: told ( signal -- flag ) close-signal = agrees @ and ;
: polite-app ['] told on-signal ;
: set-agrees ( n -- ) ['] agrees execute ['] polite-app find-host host-process @ send-value ;
' polite-app open-app  ' polite-app frame-of
T{ ' polite-app may-close? closing-app ' polite-app = job @ ' close-app-job = -> false true true }T
0 job !  close-app-job
T{ ' polite-app opened? -> true }T
1 set-agrees close-app-job
T{ ' polite-app opened? ' polite-app own-host -> false 0 }T
T{ first-process @ before = -> true }T
false canvas

\ On the desktop, all start together. One that is ended elsewhere only loses its window.
gui
look-inside system-words internals
: ticks 1 presses +! ;
: ticks2 1 presses +! ;
' ticks open-app ' ticks2 open-app ' first-app open-app
300 ms
T{ ' ticks opened? ' ticks2 opened? presses ' ticks in-app 1 > presses ' ticks2 in-app 1 > -> true true true true }T
' ticks2 find-host host-process @ end-process
\ expect: error: the process of this window has ended
\ expect: That window has been closed.
300 ms
T{ ' ticks opened? ' ticks2 opened? -> true false }T
\ While one hangs, commands and the other windows go on.
' hung-app open-app
300 ms
T{ presses ' ticks in-app 300 ms presses ' ticks in-app < -> true }T

\ Leaving the desktop and coming back changes nothing about the windows.
console
gui
300 ms
T{ ' ticks opened? ' hung-app opened? -> true true }T
console
' ticks close-window ' hung-app close-window ' first-app close-window
T{ ' ticks own-host ' hung-app own-host ' first-app own-host -> 0 0 0 }T
