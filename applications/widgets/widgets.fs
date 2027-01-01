\ Two windows that show the widgets. They are an example for other applications.

default-words ui-words internals gui-words internals
part widgets-words

180 160 440 330 window: controls
680 220 420 300 window: picture
variable clicks  variable fancy  variable amount

: draw-controls
  s" Controls" controls window
  s" Clicks:" 20 20 label  clicks @ n>text 150 20 label
  s" Add one" 20 56 180 40 button if 1 clicks +! then
  s" Reset" 220 56 180 40 button if 0 clicks ! then
  s" Fancy picture" fancy 20 120 checkbox
  s" Amount:" 20 168 label  amount @ n>text 150 168 label
  amount 100 20 196 400 slider
  s" Uptime:" 20 250 label  uptime 1000 / n>text 150 250 label ;

: ray ( n -- ) \ one line of the picture
  dup $20000 * $20a0c0 + swap
  origin-x 20 + origin-y 240 + rot
  4 * origin-x + 20 + origin-y 20 + line ;

: draw-picture
  s" Picture" picture window
  fancy @ if
    amount @ 0 ?do i ray 5 +loop
  else
    amount @ 100 20 120 380 progress
  then ;

: draw-demo
  draw-controls draw-picture
  press-window controls = if controls to current-window then ;    \ so that the desktop raises both
: begin-demo ( -- ) ['] draw-demo draw-with ;

export begin-demo

