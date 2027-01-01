\ Windows. "x y width height window: name" creates one, which can be dragged by
\ its title.

32 constant title-height
80 constant seen-width                   \ at least so much of a title can be reached
0 value dragged  0 value drag-x  0 value drag-y

structure                                \ the place of a window, and its size
  cell: window-x
  cell: window-y
  cell: window-width
  cell: window-height
end-structure window-size
\ After these, it has the same values once more: while it fills the screen, those that it will return to. The width is 0
\ there at other times.
: window-normal ( window -- address ) window-size + ;
\ The last two say how much of the width and the height is missing because the screen is too small, for a larger one.
: window-cut-width  ( window -- address ) window-size 2* + ;
: window-cut-height ( window -- address ) window-cut-width 8 + ;
: window: ( x y width height "name" -- )
  create 2swap swap , , swap , ,  here window-size 16 + dup allot erase ;
: maximised? ( window -- flag ) window-normal window-width @ 0<> ;

: window-rect ( window -- )
  >r  r@ window-x @  r@ window-y @  r@ window-width @  r> window-height @  rect! ;

\ The place of the first window that the process of an application draws is remembered (places.fs). What RESIZABLE and
\ WINDOW do with it comes before the window is drawn for the first time.
0 value remembered-window                \ or -1 before that one has been drawn, or 0 if none is remembered
0 value window-shift                     \ several windows of an application do not cover each other
create saved-place window-size allot  false value place-saved?
false value saved-maximised?             \ Then the place is the one to return to.
create place-before window-size allot  false value gripped    \ when the mouse took the window
false value place-changed?
: first-place { window wide? high? -- } \ The flags say which sizes can change.
  remembered-window -1 <> if exit then
  window to remembered-window
  place-saved? if
    saved-place window-x @ window window-x !  saved-place window-y @ window window-y !
    wide? if saved-place window-width @ window window-width ! then
    high? if saved-place window-height @ window window-height ! then
  then
  window-shift window window-x +!  window-shift window window-y +!
  place-saved? saved-maximised? and  wide? high? or 0<> and if window window window-normal window-size move then ;
: note-grip ( window -- )
  dup remembered-window = if place-before window-size move  true to gripped else drop then ;
: note-release ( -- )
  gripped 0= if exit then  false to gripped
  window-size 0 do remembered-window i + @ place-before i + @ <> if true to place-changed? then 8 +loop ;

: drag-window ( window -- )
  dup false false first-place
  dup window-rect title-height to rh
  mouse-pressed hover? and  over maximised? 0= and if
    dup note-grip  dup to dragged  mouse-x rx - to drag-x  mouse-y ry - to drag-y
  then
  mouse-down 0= if 0 to dragged  note-release then
  dup dragged = if
    mouse-x drag-x - over window-x !  mouse-y drag-y - over window-y !
    \ The place of the press moves along, or it could soon be on a widget of the window.
    mouse-x to press-x  mouse-y to press-y
  then
  \ Its title must not be behind the menu bar, and a part of it has to stay on the screen, which can become smaller.
  dup window-y dup @  screen-height title-height - min  top-edge max swap !
  dup window-width @ seen-width - negate  over window-x @ max  screen-width seen-width - min  swap window-x ! ;

\ Windows whose size can change. RESIZABLE comes before WINDOW in each frame. It lets the mouse drag the right edge, the
\ bottom edge, or the corner between them, and keeps the window on the screen. What is drawn after that can read the size
\ from the window. A least width or height of 0 means that this one always stays the same.

6 constant edge-size                     \ how near to the edge the mouse has to be
16 constant corner-size
500 constant double-click-ms
8 constant click-distance                \ The mouse can move a little between the two clicks.
1 constant right-edge  2 constant bottom-edge      \ The corner is both.
0 value sized-window                     \ the one that WINDOW draws next with a mark at the corner, or 0
0 value hot-edges                        \ those that the mouse would move, or moves now
: edges-here { window | right bottom -- edges } \ under the mouse
  window to current-window  window window-rect
  hover? 0=  mouse-y ry - title-height < or if 0 exit then
  rx rw + mouse-x - to right  ry rh + mouse-y - to bottom
  right corner-size > 0=  bottom corner-size > 0= and if right-edge bottom-edge or exit then
  right edge-size > 0= if right-edge exit then
  bottom edge-size > 0= if bottom-edge else 0 then ;
\ DRAGGED is the window while it is moved. No window has an odd address or one that is not a multiple of 8, so the sum
\ with the edges says what is resized.
: dragged-edges ( window -- edges ) dragged swap -  dup 1 4 within mouse-down and 0= if drop 0 then ;
: fit-between ( n least most -- n ) 2 pick min  max nip ;
: fit-size { size cut least most | wanted -- } \ The first two are addresses.
  size @ cut @ + to wanted  wanted least most fit-between size !  wanted size @ - 0 max cut ! ;
: drag-edges { least-width least-height window | edges -- }
  window dragged-edges to edges
  edges right-edge and if
    0 window window-cut-width !
    mouse-x drag-x + window window-x @ -  least-width  screen-width window window-x @ -  fit-between  window window-width !
    window window-x @ window window-width @ + 1- to press-x    \ stays on the edge, and so away from all widgets
  then
  edges bottom-edge and if
    0 window window-cut-height !
    mouse-y drag-y + window window-y @ -  least-height  screen-height window window-y @ -  fit-between  window window-height !
    window window-y @ window window-height @ + 1- to press-y
  then ;

\ A double click on the title makes a window fill the screen, or returns it to its place. RESIZABLE sets the size again
\ in each frame while it is maximised, as the size of the screen can change.
0 value title-pressed  0 value title-x  0 value title-y    \ when and where the mouse has pressed a title
: title-hover? ( window -- flag ) \ without the x
  dup to current-window  window-rect  title-height to rh  rw title-height - to rw  hover? ;
: double-press? { window | again? -- flag }
  mouse-pressed window title-hover? and 0= if false exit then
  uptime title-pressed - double-click-ms <
  mouse-x title-x - abs click-distance < and  mouse-y title-y - abs click-distance < and to again?
  again? if 0 else uptime then to title-pressed  mouse-x to title-x  mouse-y to title-y  again? ;
: change-maximised { window -- }
  window maximised? if
    window window-normal window window-size move  0 window window-normal window-width !
  else window window window-normal window-size move then
  \ Another part of the window is under the mouse now, and must not react to this click.
  false to mouse-pressed  -1 to press-x  -1 to press-y
  0 to dragged  window remembered-window = if true to place-changed? then ;
: fill-screen { wide? high? window -- }
  wide? if 0 window window-x !  screen-width window window-width ! then
  high? if top-edge window window-y !  screen-height top-edge - window window-height ! then ;

: resizable { least-width least-height window | edges -- }
  window least-width least-height first-place
  least-width least-height or if window double-press? if window change-maximised then then
  window maximised? if  least-width least-height window fill-screen  0 to hot-edges  exit then
  least-width if window window-width window window-cut-width least-width screen-width fit-size then
  least-height if window window-height window window-cut-height least-height screen-height top-edge - fit-size then
  window edges-here
  least-width if right-edge else 0 then  least-height if bottom-edge else 0 then  or and to edges
  mouse-pressed edges and if
    window note-grip
    window edges + to dragged
    window window-x @ window window-width @ + mouse-x - to drag-x
    window window-y @ window window-height @ + mouse-y - to drag-y
  then
  least-width least-height window drag-edges
  window dragged-edges dup 0= if drop mouse-down if 0 else edges then then to hot-edges
  window to sized-window ;
: draw-corner ( -- ) \ of the current rectangle: three short lines of dots, and the edges under the mouse
  4 1 do
    i 0 ?do  edge-colour  rx rw + 5 - i 4 * -  ry rh + 5 - j 1- i - 4 * -  2 2 box  loop
  loop
  hot-edges right-edge and if accent-colour rx rw + 2 - ry 2 rh box then
  hot-edges bottom-edge and if accent-colour rx ry rh + 2 - rw 2 box then ;

\ Draws a window and moves the origin to below its title.
: window ( title length window -- )
  dup to current-window
  dup drag-window  dup window-rect
  mouse-x mouse-y inside? if dup to top-so-far then
  drop
  window-colour rect box
  title-colour rx ry rw title-height box
  edge-colour rect frame
  current-window sized-window = if draw-corner then  0 to sized-window
  rw 44 - char-size / 0 max min  title-text-colour rx 8 + ry 8 + draw-text    \ not behind the x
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
export set-field text-field window: window resizable window-width window-height ui-demo
