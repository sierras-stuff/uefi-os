\ Windows. "x y width height window: name" creates one, which can be dragged by
\ its title.

32 constant title-height
80 constant seen-width                   \ at least so much of a title can be reached
0 value dragged  0 value drag-x  0 value drag-y

structure                                \ all that a window consists of
  cell: window-x
  cell: window-y
  cell: window-width
  cell: window-height
end-structure window-size
: window: ( x y width height "name" -- )
  create 2swap swap , , swap , , ;

: window-rect ( window -- )
  >r  r@ window-x @  r@ window-y @  r@ window-width @  r> window-height @  rect! ;

: drag-window ( window -- )
  dup window-rect title-height to rh
  mouse-pressed hover? and if
    dup to dragged  mouse-x rx - to drag-x  mouse-y ry - to drag-y
  then
  mouse-down 0= if 0 to dragged then
  dup dragged = if
    mouse-x drag-x - over window-x !  mouse-y drag-y - over window-y !
    \ The place of the press moves along, or it could soon be on a widget of the window.
    mouse-x to press-x  mouse-y to press-y
  then
  \ Its title must not be behind the menu bar, and a part of it has to stay on the screen, which can become smaller.
  dup window-y dup @  screen-height title-height - min  top-edge max swap !
  dup window-width @ seen-width - negate  over window-x @ max  screen-width seen-width - min  swap window-x ! ;

\ Draws a window and moves the origin to below its title.
: window ( title length window -- )
  dup to current-window
  dup drag-window  dup window-rect
  mouse-x mouse-y inside? if dup to top-so-far then
  drop
  window-colour rect box
  title-colour rx ry rw title-height box
  edge-colour rect frame
  title-text-colour rx 8 + ry 8 + draw-text
  rx to origin-x  ry title-height + to origin-y
  s" x" rw 28 - -28 24 24 button if true to closed then ;

\ A dialog that an application draws after its own window. CLOSED must keep what it says about that one.
: inner-window ( title length window xt -- closed? ) \ The word draws what is in it.
  closed { place xt closed? }
  false to closed  place window  xt execute
  closed  closed? to closed ;

\ An example. Run it with: ui-demo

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
: ui-demo ['] draw-demo run-ui ;

export origin-x origin-y frame line ui-key close-ui run-ui label button
export checkbox slider scrollbar progress field: field-text clear-field
export set-field text-field window: window ui-demo
