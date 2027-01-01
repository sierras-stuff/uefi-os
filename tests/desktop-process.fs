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
\ After an error there, the process is ended by the task of the desktop, here by hand.
frame-word constant right-word
' fails to frame-word  end-desktop-process
T{ ' frame-in-process catch -> -1 }T
\ expect: error: divide error
right-word to frame-word  end-desktop-process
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
