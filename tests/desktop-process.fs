\ The process of the desktop (src/kernel/gui/desktop-process.fs): what it may ask for, and what happens when it ends or fails.
\ Most frames are drawn by hand, without the task of the desktop.
new
look-inside
system-words internals ui-words internals gui-words internals desktop-words internals
true canvas
variable drawn  0 drawn !  variable mark  0 mark !
: note-drawn ( n -- ) drawn @ 10 * + drawn ! ;       \ the last windows, as digits
300 100 200 100 window: frame1  : window1 s" One" frame1 window 1 note-drawn ;
300 300 200 100 window: frame2  : window2 s" Two" frame2 window 2 note-drawn ;
300 500 200 100 window: frame3  : window3 s" Three" frame3 window 3 note-drawn ;
\ These run in the process, which has a copy of the words defined before it starts.
: count-layers ( -- n ) layer-count ;
: fails ( -- ) 1 0 / drop ;
: there-count ( -- n ) 0 1 ['] count-layers desktop-process in-process ;
: still ( -- ) false to mouse-pressed false to mouse-released 0 to ui-key ;
: frame-now ( -- ) 0 to top-so-far  0 drawn !  frame-in-process  still ;
: last-three ( -- n ) frame-now drawn @ ;
still  600 700 to mouse-y to mouse-x

\ The process has the order, and the kernel draws the windows in it. Its copy of the order is another one than the kernel's.
' window1 open-window ' window2 open-window ' window3 open-window
T{ last-three ' window1 show-window last-three -> 123 231 }T
T{ there-count app-count = -> true }T
T{ desktop-process last-three drop desktop-process = -> true }T

\ A new process draws the same windows in the same order, as the kernel knows which was used last.
\ It can be at the address of the old one, so a value shows which it is.
1 mark desktop-process send-value  desktop-process end-process
T{ last-three mark desktop-process get-value -> 231 0 }T
\ That includes windows that were opened later, and have not asked to come to the top.
: window4 s" Four" frame2 window 4 note-drawn ;
' window4 open-window
T{ last-three end-desktop-process last-three -> 2314 2314 }T
' window4 close-window
\ After an error there, the process is ended by the task of the desktop, here by hand.
frame-word constant right-word
' fails to frame-word  end-desktop-process
T{ ' frame-in-process catch -> -1 }T
\ expect: error: divide error
right-word to frame-word  end-desktop-process
true canvas                              \ An error turns it off.
T{ desktop-process last-three -> 0 231 }T

\ Values of the interface come back if the desktop has changed them. Otherwise what a window has set stays.
: sets-focus s" Two" frame2 window  9 to focus ;
' sets-focus open-window
T{ 5 to focus frame-now focus -> 9 }T
' sets-focus close-window  0 to focus

\ A question of a command: the dialog is in the process, and the kernel gets the answer.
T{ s" Now?" s" Yes|No" false set-question open-now frame-now answer-choice -> -1 }T
T{ key-enter to ui-key frame-now answer-choice -> 0 }T
0 to question-number  frame-now

\ A window can change the scale of the screen in the middle of a frame. What was drawn before is left out.
: enlarges s" Two" frame2 window  screen-scale 1 = if 2 set-scale then ;
' enlarges open-window
T{ last-three drop screen-scale last-three drop screen-scale -> 2 2 }T
' enlarges close-window  1 set-scale
T{ last-three screen-scale -> 231 1 }T

\ The process draws on a canvas of its own, and the kernel only copies the pixels of images there. AT reads the screen.
driver-words internals
: at ( x y -- n ) screen-scale * screen-stride *  swap screen-scale * + 4 * screen + l@ ;
create two-pixels 8 allot  $112233 colour>pixel two-pixels l!  $445566 colour>pixel two-pixels 4 + l!
\ The text of the prompt goes over the picture after each line, so everything has to be shown again.
: screen-now ( -- ) true to redraw  last-three drop ;
: with-image s" Two" frame2 window  two-pixels 2 400 350 2 1 draw-image  $00ff00 401 350 1 1 box ;
' with-image open-window
T{ screen-now 400 350 at 401 350 at 402 350 at -> $112233 $00ff00 window-colour }T
T{ area canvas-pixels desktop-process get-value dup 0<> swap area canvas-pixels @ <> -> true true }T
\ If the driver has ended, the next frame starts it again. A new process of the desktop makes a new canvas.
T{ graphics-driver stop-server screen-now 400 350 at -> $112233 }T
T{ end-desktop-process drawing-process screen-now 400 350 at drawing-process 0> -> 0 $112233 true }T
' with-image close-window
\ With a process, the pixels are copied from there.
: from-there s" Two" frame2 window  two-pixels 2 400 350 2 1 draw-image ;
' from-there open-app
: until-drawn ( -- ) begin last-three drop ['] from-there own-host host-length @ until screen-now ;
T{ until-drawn 400 350 at 401 350 at -> $112233 $445566 }T
' from-there close-window
\ COPY-IMAGE only accepts the place of an image in the last picture, and a canvas that the process has.
here 0 0 leave-picture  0 area canvas-pixels @ copy-image
\ expect: error: there is no such image
true canvas
: wrong-canvas ( -- ) 0 here copy-image ;
end-desktop-process last-three drop
0 0 ' wrong-canvas desktop-process in-process
\ expect: error: that is no canvas
end-desktop-process  true canvas

\ Only this process can use the services for it.
: in-another ( xt -- ) process { xt new } 0 0 xt new ['] in-process catch new end-process throw ;
: asks-windows ( -- ) here 1 window-states drop ;
' asks-windows in-another
\ expect: error: only the desktop can do this
: starts-entry ( -- ) 0 0 start-entry ;
' starts-entry in-another
\ expect: error: only the desktop can do this
: draws-window ( -- ) 1 true draw-open-window drop ;
' draws-window in-another
\ expect: error: only the desktop can do this
: answers ( -- ) s" " 0 1 answer-question ;
' answers in-another
\ expect: error: only the desktop can do this
: takes-picture ( -- ) here copy-picture ;
' takes-picture in-another
\ expect: error: this process cannot use the screen

' window1 close-window ' window2 close-window ' window3 close-window  frame-now
end-desktop-process  no-window  0 to focus  still
false canvas page

\ With its task: if the process ends, the next frame has another one.
gui
desktop-process 100 ms end-process 300 ms desktop-alive? .
\ expect: gui desktop-process 100 ms end-process 300 ms desktop-alive? . -1  ok
console
\ Without the desktop, there is no such process.
T{ desktop-process -> 0 }T
new
