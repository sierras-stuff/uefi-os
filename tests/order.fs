\ What the desktop keeps to itself (src/user/desktop): the order of the windows, and the dialog for a question. Frames are drawn
\ by hand, without its task.
new
look-inside
true canvas
variable drawn  0 drawn !
: note-drawn ( n -- ) drawn @ 10 * + drawn ! ;       \ the last windows, as digits
300 100 200 100 window: frame1  : window1 s" One" frame1 window 1 note-drawn ;
300 300 200 100 window: frame2  : window2 s" Two" frame2 window 2 note-drawn ;
300 500 200 100 window: frame3  : window3 s" Three" frame3 window 3 note-drawn ;
: still ( -- ) false to mouse-pressed false to mouse-released 0 to ui-key ;
: frame-now ( -- ) top-so-far to top-window  0 to top-so-far  0 drawn !  draw-desktop  still ;
: last-three ( -- n ) frame-now drawn @ ;
still  600 700 to mouse-y to mouse-x

\ New windows come to the top, and one that is open already stays where it is.
' window1 open-window ' window2 open-window ' window3 open-window
T{ last-three ' window1 open-window last-three -> 123 123 }T
\ SHOW-WINDOW brings one to the top. Several requests before a frame are followed in their order.
T{ ' window2 show-window last-three -> 132 }T
T{ ' window3 show-window ' window1 show-window last-three last-three -> 231 231 }T
T{ ' window3 show-window ' window1 show-window ' window3 show-window last-three -> 213 }T
\ A request counts only once, so a click afterwards stays. The press does not change the frame in which it happens.
: press-at ( x y -- ) 2dup to mouse-y to mouse-x frame-now frame-now
  to press-y to press-x  top-so-far to press-window  true to mouse-pressed ;
T{ 350 350 press-at last-three last-three -> 213 132 }T
\ The kernel gets to know which window was used last. A press beside all of them changes nothing.
T{ newest-app ' window2 = ' window3 show-window newest-app ' window3 = -> true true }T
T{ 50 700 press-at last-three last-three -> 123 123 }T
\ A window that closes is not drawn any more, and the others keep their order. Its number is not used again.
: number-of ( xt -- n ) find-app app-number @ ;
' window2 number-of constant old-number
T{ ' window2 close-window last-three ' window2 open-window last-three -> 13 132 }T
T{ ' window2 number-of old-number > old-number numbered-app old-number true draw-open-window -> true 0 false }T
\ It can also close between the beginning of a frame and its turn.
: closes-next s" Two" frame2 window  ['] window3 close-window ;
' window2 close-window ' closes-next open-window ' window3 show-window
T{ last-three ' window3 opened? -> 1 false }T
T{ last-three layer-count app-count = -> 1 true }T
' closes-next close-window ' window1 close-window  frame-now

\ A question: the desktop opens a dialog in the next frame, and its answer goes to the kernel. The focus goes back.
: question ( name? -- ) >r s" Now?" s" Yes|No" r> set-question open-now ;
: dialog-at ( -- flag ) top-so-far dialog-frame = ;
5 to focus
T{ false question dialog-open frame-now dialog-open focus dialog-frame = answer-choice -> false true true -1 }T
T{ key-enter to ui-key frame-now answer-choice dialog-open focus -> 0 false 5 }T
\ It is not shown again while the command has not noticed the answer, and a later question is another one.
T{ frame-now dialog-open -> false }T
T{ true question frame-now dialog-open focus dialog-name = -> true true }T
T{ char x to ui-key frame-now key-enter to ui-key frame-now answer-name count s" x" text= answer-choice focus -> true 0 5 }T
\ If the command is stopped, the dialog closes. An answer to a question that is not open is ignored.
T{ false question frame-now 0 to question-number frame-now dialog-open focus -> false 5 }T
T{ false question s" " 1 open-question 1- answer-question answer-choice s" " 1 open-question answer-question answer-choice -> -1 1 }T
T{ 0 to question-number s" " 0 0 answer-question answer-choice -> 1 }T
\ Meanwhile a command may have given the focus to something else, which keeps it.
T{ false question frame-now 7 to focus 0 to question-number frame-now focus -> 7 }T
frame-now  0 to focus  no-window  still
false canvas page
new
