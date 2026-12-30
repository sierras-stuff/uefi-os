\ The widgets of src/common/ui/: buttons, checkboxes, sliders, windows and text fields.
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
no-window
false canvas page
