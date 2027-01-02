\ The widgets of src/user/ui/: buttons, checkboxes, sliders, windows and text fields.
\ No mouse is needed. The tests set the variables that a real one would change.
look-inside
true canvas

\ MOUSE! pretends that the mouse was pressed at one place and is now at another.
: mouse! to mouse-y to mouse-x to press-y to press-x ;

\ A button counts only if the mouse was pressed and released on it.
: click mouse! true to mouse-released s" b" 100 100 50 30 button false to mouse-released ;
T{ 110 110 120 120 click 10 10 120 120 click 110 110 10 10 click -> true false false }T

\ Widgets that change a variable: a checkbox, a slider and a scrollbar. The last two
\ stop at their ends when the mouse goes further.
variable setting
: toggle 105 105 105 105 mouse! true to mouse-released s" c" setting 100 100 checkbox false to mouse-released setting @ ;
T{ toggle toggle -> true false }T
: slide 110 110 rot 110 mouse! true to mouse-down setting 100 100 100 101 slider false to mouse-down setting @ ;
T{ 150 slide 0 slide 999 slide -> 50 0 100 }T
: scroll 110 110 rot 110 swap mouse! true to mouse-down setting 100 20 100 100 200 scrollbar false to mouse-down setting @ ;
T{ 200 scroll 0 scroll 999 scroll -> 40 0 80 }T

\ A window follows the mouse while the button is down, and not after that.
100 100 200 100 window: w
: press-title 150 110 150 110 mouse! true to mouse-down true to mouse-pressed w drag-window false to mouse-pressed ;
: drag-to to mouse-y to mouse-x w drag-window false to mouse-down w drag-window ;
\ The place of the press moves with the window, so that it stays on the title.
T{ press-title 170 140 drag-to w @ w cell+ @ press-x press-y -> 120 130 170 140 }T
T{ 500 500 drag-to w @ -> 120 }T

\ A window of another size. The mouse drags the right edge, the bottom edge or the corner.
100 100 300 200 window: wide
: step-frame ( -- ) 200 150 wide resizable  wide to top-window ;
: edge-at ( x y -- ) to mouse-y to mouse-x  step-frame ;
: take-edge ( x y -- ) edge-at  true to mouse-down true to mouse-pressed step-frame false to mouse-pressed ;
: drop-edge ( -- ) false to mouse-down  wide drag-window  step-frame ;
: size-of ( -- width height ) wide window-width @ wide window-height @ ;
wide to top-window
T{ 250 250 edge-at hot-edges 397 250 edge-at hot-edges 250 297 edge-at hot-edges 390 290 edge-at hot-edges -> 0 1 2 3 }T
\ The title only moves the window, and behind another window nothing happens.
T{ 398 110 edge-at hot-edges 0 to top-window 397 250 to mouse-y to mouse-x 200 150 wide resizable hot-edges -> 0 0 }T
wide to top-window
T{ 397 250 take-edge 447 280 edge-at size-of drop-edge 500 300 edge-at size-of -> 350 200 350 200 }T
T{ 250 297 take-edge 300 347 edge-at size-of drop-edge -> 350 250 }T
T{ 445 345 take-edge 395 295 edge-at size-of hot-edges -> 300 200 3 }T
\ Not smaller than the least size, and not beyond the screen. The place of the press stays on the edge.
T{ 0 0 edge-at size-of press-x press-y -> 200 150 299 249 }T
T{ 5000 5000 edge-at size-of -> screen-width 100 - screen-height 100 - }T
T{ 395 295 edge-at size-of drop-edge -> 300 200 }T
\ Dragging the title does not change the size.
150 110 to mouse-y to mouse-x  150 to press-x 110 to press-y
true to mouse-down true to mouse-pressed step-frame wide drag-window false to mouse-pressed
T{ 160 120 edge-at wide drag-window wide window-x @ size-of drop-edge -> 110 300 200 }T
100 wide window-x ! 100 wide window-y !
\ A direction without a least size stays the same.
: only-height ( -- ) 0 150 wide resizable ;
T{ 397 250 to mouse-y to mouse-x only-height hot-edges 395 295 to mouse-y to mouse-x only-height hot-edges -> 0 2 }T
\ If the screen becomes smaller, so does the window. An edge that was not taken does not move with the mouse.
T{ 9999 wide window-width ! 9999 wide window-height ! 0 0 edge-at size-of -> screen-width screen-height top-edge - }T
\ It gets its size back when the screen is larger again, unless the mouse has changed it in the meantime.
0 wide window-cut-width !  0 wide window-cut-height !
300 wide window-width ! 200 wide window-height !
: with-screen ( width height -- ) screen-height screen-width 2swap to screen-height to screen-width  step-frame  to screen-width to screen-height ;
T{ 250 180 with-screen size-of step-frame size-of -> 250 180 top-edge - 300 200 }T
\ A double click on the title makes the window fill the screen, and another one returns it to its place. Nothing else
\ of the window reacts to that click.
100 100 300 200 window: full
: full-frame ( -- ) 200 150 full resizable  full drag-window ;
: press-at ( x y -- ) 2dup to press-y to press-x to mouse-y to mouse-x  true to mouse-down true to mouse-pressed full-frame ;
: let-go ( -- ) false to mouse-pressed false to mouse-down full-frame ;
: double-click ( x y -- ) 2dup press-at let-go press-at ;
: long-ago ( -- ) -1000 +to title-pressed ;
: full-place ( -- x y width height ) full window-x @ full window-y @ full window-width @ full window-height @ ;
: fills? ( -- flag ) full-place screen-height top-edge - = swap screen-width = and swap top-edge = and swap 0= and ;
full to top-window
long-ago
T{ 150 110 double-click mouse-pressed press-x fills? let-go fills? -> false -1 true true }T
\ Then neither the title nor an edge can be dragged, and the window follows the size of the screen.
T{ 150 top-edge 10 + press-at false to mouse-pressed 300 to mouse-x 300 to mouse-y full-frame fills? dragged let-go -> true 0 }T
T{ screen-width 2 - 300 press-at hot-edges dragged let-go -> 0 0 }T
T{ 7 full window-width ! full-frame fills? long-ago -> true }T
T{ 150 top-edge 10 + double-click full-place let-go full-place -> 100 100 300 200 100 100 300 200 }T
\ Two clicks at different times or places are no double click, and neither are two on the x or below the title.
long-ago T{ 150 110 press-at let-go long-ago 150 110 press-at let-go full maximised? -> false }T
long-ago T{ 150 110 press-at let-go 170 110 press-at let-go full maximised? -> false }T
long-ago T{ 390 110 double-click let-go 200 200 double-click let-go full maximised? -> false }T
\ With a fixed width, only the height changes. A window of a fixed size stays as it is.
long-ago 150 110 press-at let-go
: press-fixed ( least-height -- ) true to mouse-pressed 0 swap full resizable false to mouse-pressed ;
T{ 150 press-fixed full-place -> 100 top-edge 300 screen-height top-edge - }T
long-ago top-edge 10 + to mouse-y
T{ 150 press-fixed 150 press-fixed full-place -> 100 100 300 200 }T
long-ago 110 to mouse-y  T{ 0 press-fixed 0 press-fixed full maximised? -> false }T
long-ago no-window
\ A title that is too long ends before the x.
0 to top-window  w window-width @ 100 w window-width !
: long-title ( -- ) s" a title that is too long for it" w window ;
T{ long-title -> }T
w window-width !  no-window

\ A text field: typing, moving, deleting, and what happens when it is full
10 field: f
: type-key f to field edit-field ;
T{ char a type-key char b type-key char c type-key char d type-key f field-text nip -> 4 }T
T{ key-left type-key key-backspace type-key char X type-key f field-text swap l@ -> 4 $64586261 }T
T{ key-home type-key key-delete type-key key-end type-key f field-text nip field-cursor @ -> 3 3 }T
T{ s" 0123456789abc" f set-field f field-text nip key-home type-key char ! type-key f field-text nip -> 10 10 }T
T{ key-clear type-key f field-text nip -> 0 }T

\ Only the window on top reacts to the mouse.
T{ 110 110 110 110 w to top-window click 0 to top-window -> false }T

\ Menus of a window. Pressing a title opens one, and letting go on an item chooses it. The
\ first frame after moving only notes what is under the mouse.
0 value chosen-item
: draw-menus
  w to current-window  0 to top-so-far  400 menu-bar
  s" One" menu if
    s" a" s" Ctrl-A" menu-item if 1 to chosen-item then  s" b" s" " menu-item if 2 to chosen-item then then
  s" Two" menu if s" c" s" " menu-item if 3 to chosen-item then then ;
: menu-frame ( -- ) draw-menus top-so-far w max to top-window ;
: move-to ( x y -- ) to mouse-y to mouse-x menu-frame menu-frame ;
: press-there ( -- )
  mouse-x to press-x mouse-y to press-y  top-window to press-window
  true to mouse-down true to mouse-pressed menu-frame false to mouse-pressed menu-frame ;
: let-go ( -- ) false to mouse-down true to mouse-released menu-frame false to mouse-released menu-frame ;
0 to origin-x 0 to origin-y  w to top-window
20 10 move-to press-there let-go
T{ open-bar w = open-title chosen-item -> true 1 0 }T
\ Its items are on top of the window. Choosing one closes the menu.
20 60 move-to
T{ top-window w = press-there chosen-item let-go chosen-item open-bar -> false 0 2 0 }T
\ Pressing the title again closes it, and so do Esc and pressing something else.
20 10 move-to press-there let-go press-there let-go
T{ open-bar -> 0 }T
press-there let-go key-escape to ui-key menu-frame
T{ open-bar ui-key -> 0 0 }T
press-there let-go  300 200 move-to press-there let-go
T{ open-bar chosen-item -> 0 2 }T
\ The other title: with a click, and by moving there with the button down
20 10 move-to press-there let-go 100 10 move-to
T{ open-title press-there let-go open-bar w = open-title -> 1 true 2 }T
press-there let-go  20 10 move-to press-there 100 10 move-to
T{ open-title 100 40 move-to let-go chosen-item open-bar -> 2 3 0 }T
\ The items of a menu as a list: one stands for a key, and one runs a word.
: choose-nine 9 to chosen-item ;
: got-key ( key -- ) 100 + to chosen-item ;
items: some-items
  7 presses: Seven|Ctrl-G
  ' choose-nine runs: Nine
: draw-menus w to current-window  0 to top-so-far  400 menu-bar s" One" menu if some-items ['] got-key menu-items then ;
: menu-frame ( -- ) draw-menus top-so-far w max to top-window ;
: go-to-row ( x y x y -- ) mouse! menu-frame menu-frame ;
: choose-row ( y -- )
  20 10 20 10 go-to-row  w to press-window true to mouse-down true to mouse-pressed menu-frame false to mouse-pressed
  20 swap 2dup go-to-row  false to mouse-down true to mouse-released menu-frame false to mouse-released ;
0 to open-bar  w to top-window
T{ 35 choose-row chosen-item open-bar -> 107 0 }T
T{ 60 choose-row chosen-item open-bar -> 9 0 }T

\ Drop-down lists. A press opens the list, which covers what is below, and letting go on an item chooses it.
: three-items ( -- ) s" x" s" " menu-item if 11 to chosen-item then s" y" s" " menu-item if 12 to chosen-item then s" z" s" " menu-item if 13 to chosen-item then ;
200 value list-place
: draw-menus w to current-window 0 to top-so-far begin-lists s" now" 20 40 200 ['] three-items drop-down drop s" low" 20 list-place 100 ['] three-items drop-down drop draw-open-list ;
: menu-frame ( -- ) draw-menus top-so-far w max to top-window ;
0 to open-bar  0 to chosen-item  w to top-window
: go-to-row ( x y x y -- ) mouse! menu-frame menu-frame ;
: press-list ( y -- ) 30 swap 2dup go-to-row  w to press-window true to mouse-down true to mouse-pressed menu-frame false to mouse-pressed menu-frame ;
: let-go-at ( y -- ) 30 swap 2dup go-to-row false to mouse-down true to mouse-released menu-frame false to mouse-released menu-frame ;
T{ 50 press-list open-bar w = open-title list-word ' three-items = -> true 1 true }T
T{ 50 let-go-at open-bar w = chosen-item 68 row-height + 5 + let-go-at chosen-item open-bar -> true 0 12 0 }T
\ The list is as wide as its widget, and a second press closes it.
T{ 210 press-list 210 let-go-at open-title item-wide 210 press-list open-bar -> 2 100 0 }T
\ Near the lower edge of the screen, it is moved up, so that all of it is visible.
screen-height 30 - to list-place  w to top-window
T{ list-place 5 + press-list menu-frame item-y -> screen-height }T
T{ screen-height 5 - let-go-at chosen-item -> 13 }T
0 to open-bar  w to top-window

\ A list in a window: the wheel moves it up to its ends, a click chooses, and the keys go from line to line.
create ten-state list-state allot  0 ten-state list-top !  -1 ten-state list-chosen !
: ten-name ( n -- text length ) n>text ;
: ten-list ( -- clicked? ) w to current-window 10 4 20 40 200 ['] ten-name ten-state list-box ;
: wheel-list ( n -- top ) to wheel ten-list drop 0 to wheel ten-state list-top @ ;
T{ 30 50 30 50 mouse! 1 wheel-list 9 wheel-list -9 wheel-list -> 3 6 0 }T
T{ 300 300 300 300 mouse! 1 wheel-list -> 0 }T
T{ 30 40 line-height 2 * + 3 + 2dup mouse! true to mouse-pressed ten-list false to mouse-pressed ten-list ten-state list-chosen @ -> true false 2 }T
T{ key-down 10 ten-state move-chosen key-up 10 ten-state move-chosen char x 10 ten-state move-chosen ten-state list-chosen @ -> true true false 2 }T
T{ 9 ten-state list-chosen ! key-down 10 ten-state move-chosen ten-state list-chosen @ ten-state 4 show-chosen ten-state list-top @ -> true 9 6 }T
T{ 1 ten-state list-chosen ! ten-state 4 show-chosen ten-state list-top @ -> 1 }T
no-window
false canvas page
