\ Where the windows of applications were last, and the file windows.txt. First the words for the file, in the
\ kernel. Then an application with a window is started, moved and started again.
new
include libraries/reference/reference.fs                  \ for CONTAINS?
look-inside
default-words reference-words internals file-words internals ui-words internals system-words internals gui-words internals
first-process @ constant before
mouse-x constant old-x  mouse-y constant old-y
: saved ( n -- n ) cells saved-place + @ ;
: to-places ( text length -- ) 2dup over + swap ?do i c@ [char] | = if 10 i c! then loop  s" windows.txt" write-file ;
: recalled? ( -- flag ) s" a.app" recall-place place-saved? ;

\ Without a file, or without a line that makes sense, there is no place.
T{ recalled? remembered-window -> false -1 }T
s" # notes|aa.app: 1 2 3 4|a.app: 10 -20 300 400|b.app: 5 6 7 8|" to-places
T{ recalled? 0 saved 1 saved 2 saved 3 saved -> true 10 -20 300 400 }T
s" a.app: 10 20 300|" to-places  T{ recalled? -> false }T
s" a.app: 10 20 wide 400|" to-places  T{ recalled? -> false }T
s" a.app|a.app 1 2 3 4||a.app:" to-places  T{ recalled? -> false }T
s" " to-places  T{ recalled? -> false }T

\ The first window that is drawn gets the place, and its size only in the directions that can change.
100 100 300 200 window: one
100 100 300 200 window: two
: place-of ( window -- x y width height ) { w } w window-x @ w window-y @ w window-width @ w window-height @ ;
: normal ( window -- ) { w } 100 w window-x ! 100 w window-y ! 300 w window-width ! 200 w window-height ! ;
: frame-of-one ( -- ) 200 0 one resizable  one drag-window  0 0 two resizable  two drag-window ;
0 to top-window  no-window
s" # notes|a.app: 110 120 330 440|b.app: 5 6 7 8|" to-places
recalled? drop frame-of-one
T{ one place-of two place-of -> 110 120 330 200 100 100 300 200 }T
\ Only once
one normal frame-of-one
T{ one window-x @ -> 100 }T
\ The windows of one application do not cover each other.
2 set-window-number recalled? drop frame-of-one
T{ one window-x @ one window-y @ -> 70 80 }T
0 set-window-number

\ The place is written when the mouse lets go of a window that has changed. The rest of the file stays.
: take ( window x y -- ) to mouse-y to mouse-x  to top-window  true to mouse-pressed true to mouse-down frame-of-one false to mouse-pressed ;
: move-to ( x y -- ) to mouse-y to mouse-x frame-of-one ;
: let-go ( -- ) false to mouse-down frame-of-one ;
: written ( -- text length ) \ The memory is not given back here.
  s" a.app" save-place  s" windows.txt" read-file ;
: lines-are? ( text length wanted length -- flag ) 2dup over + swap ?do i c@ [char] | = if 10 i c! then loop text= ;
one normal  recalled? drop frame-of-one
one 150 130 take  180 150 move-to  let-go
T{ place-changed? one place-of -> true 140 140 330 200 }T
T{ written s" # notes|b.app: 5 6 7 8|a.app: 140 140 330 200|" lines-are? place-changed? -> true false }T
one 469 300 take  399 300 move-to
T{ place-changed? -> false }T
let-go
T{ written s" # notes|b.app: 5 6 7 8|a.app: 140 140 260 200|" lines-are? -> true }T
\ A click on the title, or moving another window, changes nothing.
one 150 150 take let-go  T{ place-changed? -> false }T
two 110 110 take 210 210 move-to let-go  T{ two window-x @ place-changed? -> 200 false }T
\ For a window that fills the screen, the file has the place that it will return to.
one change-maximised frame-of-one
T{ written s" # notes|b.app: 5 6 7 8|a.app: 140 140 260 200 maximised|" lines-are? -> true }T
one change-maximised one normal  recalled? drop frame-of-one
T{ one maximised? one window-width @ one window-height @ -> true screen-width 200 }T
one change-maximised frame-of-one
T{ one place-of place-changed? -> 140 140 260 200 true }T
T{ written s" # notes|b.app: 5 6 7 8|a.app: 140 140 260 200|" lines-are? -> true }T
\ The first line of a new file explains it.
delete windows.txt  -1000 +to title-pressed    \ no double click
one 150 150 take 160 150 move-to let-go
T{ written over c@ -rot s" a.app: 150 140 260 200" contains? -> char # true }T
0 to remembered-window  no-window

\ An application: the second process has the window where the mouse has left it in the first one.
true canvas
: clock-window ( -- xt ) s" Clock" check-application entry-word @ last-window ;
: clock-host ( -- host ) clock-window own-host ;
: clock-step ( -- ) begin-hosts clock-host host-process @ wait-for-process clock-host show-host ;
: clock-address ( -- address ) clock-host host-window @ ;
: clock-place ( -- x y ) clock-address dup clock-window window-process get-value swap cell+ clock-window window-process get-value ;
: start-clock ( -- ) s" Clock" start-application clock-step clock-step ;
start-clock  clock-place constant clock-y constant clock-x
clock-address dup to top-window to press-window
clock-x 20 + dup to mouse-x to press-x  clock-y 10 + dup to mouse-y to press-y
true to mouse-down true to mouse-pressed clock-step false to mouse-pressed
50 +to mouse-x 30 +to mouse-y clock-step
T{ clock-place -> clock-x 50 + clock-y 30 + }T
T{ s" windows.txt" read-file s" clock.app" contains? -> false }T
false to mouse-down clock-step
T{ s" windows.txt" read-file s" applications/system/clock/clock.app: " contains? -> true }T
clock-window close-window  no-window
start-clock
T{ clock-place -> clock-x 50 + clock-y 30 + }T
clock-window close-window
\ A file with something else in it does not keep an application from starting.
s" applications/system/clock/clock.app: everywhere" to-places
start-clock
T{ clock-place -> clock-x clock-y }T
clock-window close-window
T{ first-process @ before = -> true }T
\ The next test can have a window at the same address as the clock had here.
no-window  0 to top-so-far  0 to focus  old-x to mouse-x old-y to mouse-y  false canvas page
delete windows.txt
