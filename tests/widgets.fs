\ The widgets of src/forth/ui/: buttons, checkboxes, sliders, windows and text fields.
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
false canvas page
