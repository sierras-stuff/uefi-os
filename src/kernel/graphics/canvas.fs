\ The canvas and the list of the kernel, which has the desktop. Both are in memory that it shares with the driver of
\ the screen (drivers/graphics/graphics.fs). SHOW has the driver draw the list on the canvas, and copy to the screen
\ what has changed.

\ ---- Drawing without a canvas

: list-request ( -- scale n text length ) screen-scale 1 list-text ;
: draw-and-wait ( -- )
  graphics-driver 0= abort" there is no screen with a driver"
  list-text nip if list-request graphics-draw graphics-driver ask-with 2drop drop then  clear-list ;
' draw-and-wait to draw-list
\ For a process, without waiting, as the kernel cannot wait for one process while it works for another.
: draw-for-caller ( -- )
  list-text nip 0= if exit then
  list-request make-request graphics-draw graphics-driver false this-task post 0= if not-yet then ;
: box-for ( colour x y width height -- ) alone canvas? if (box) exit then  clear-list (box) draw-for-caller ;
: draw-text-for ( text length colour x y -- )
  alone >r >r >r borrow r> r> r>
  canvas? if (draw-text) exit then  clear-list (draw-text) draw-for-caller ;
5 0 ' box-for service-by box
5 0 ' draw-text-for service-by draw-text

\ ---- The canvas

true value redraw                        \ whether something else may have changed the screen
: shared-bytes ( n -- address ) 4095 + 4096 / graphics-driver share-pages ;
: new-canvas ( scale -- address ) canvas-bytes shared-bytes ;
: make-list ( -- ) list-bytes shared-bytes list-bytes use-list ;

\ A window that the kernel draws gets a list of its own, like a process, so OTHER-AREA has the other one of the two.
area-size buffer: other-area  other-area area-size erase
false value window-list?                 \ whether BOX and DRAW-TEXT add to that of a window
: swap-cells ( address address -- ) 2dup @ swap @ rot ! swap ! ;
: swap-both ( offset -- ) dup area + swap other-area + swap-cells ;
: switch-lists ( -- )
  0 canvas-pixels swap-both  0 list-start swap-both  0 list-end swap-both  0 list-limit swap-both
  window-list? 0= to window-list? ;
\ For what has to reach the canvas even then. The flag says what to go back to.
: to-canvas ( -- flag ) window-list? dup if switch-lists then ;
: from-canvas ( flag -- ) window-list? <> if switch-lists then ;

: canvas ( flag -- )
  alone >bool { flag }
  flag area canvas-pixels @ 0= and if
    graphics-driver 0= abort" there is no screen with a driver"  screen-scale new-canvas area canvas-pixels !
  then
  flag canvas-in-use @ <> if clear-list then
  flag canvas-in-use !  true to redraw ; \ Text may have changed the screen.

: ask-show ( -- code )
  mouse drop { x y }
  area canvas-pixels @ screen-scale x y redraw list-text 7  here 0 graphics-show graphics-driver ask-with nip nip ;
: shared-again ( address bytes -- address ) \ the same contents in memory that the current driver has
  { old bytes | new }  bytes shared-bytes to new  old new bytes move  old unshare-memory  new ;
: renew-canvas ( -- ) \ for a driver that has started again
  area canvas-pixels @ screen-scale canvas-bytes shared-again area canvas-pixels !
  list-text { old length }
  old list-bytes shared-again list-bytes use-list  length area list-end +!  true to redraw ;
: show ( -- ) \ the canvas, with the mouse pointer on top
  undisturbed
  canvas? 0= if exit then
  ['] ask-show catch if unshared-canvas then
  if renew-canvas ask-show abort" the driver of the screen does not work" then
  clear-list  false to redraw ;

\ Another scale. What has been drawn in this frame is lost, so the next one has to follow soon.
: change-scale ( n -- )
  undisturbed { scale | old new window? -- }
  to-canvas to window?  area canvas-pixels @ to old
  old if scale new-canvas to new then
  scale use-scale  clear-list  true to redraw
  old if new area canvas-pixels !  old unshare-memory then
  scale set-console-scale  window? from-canvas ;

\ ---- Pictures of windows (common/graphics/pictures.fs). The process is 0 for one that the kernel has drawn.

: paint-commands { address length | start -- } \ without the list of the canvas, for more than fits there
  paint-list  area list-start @ to start
  address area list-start !  address length + area list-end !  paint-list
  start area list-start !  start area list-end ! ;
: add-commands { address length -- }
  length list-bytes longest-command - > if address length paint-commands exit then
  area list-end @ length + area list-limit @ > if paint-list then
  address area list-end @ length move  length area list-end +! ;
: copy-own-rows { source row target target-row bytes rows -- }
  rows 0 ?do  source i row * +  target i target-row * +  bytes move  loop ;
\ If the process does not have the memory any more, the image is left out. That can happen to a window that is late,
\ as its last picture stays.
: copy-image { command process -- }
  paint-list
  command image-source @  command image-row @
  command command-x l@ command command-y l@ canvas-place  area canvas-row @
  command command-width l@ 4 *  command command-height l@
  process if process copy-rows drop else copy-own-rows then ;
: add-picture ( address length process -- ) \ one that is valid
  alone { address length process | at from }
  begin at length < while
    address at +  dup command-length l@ image-length = if
      address from + at from - add-commands  dup process copy-image
      command-size l@ +to at  at to from
    else command-size l@ +to at then
  repeat
  address from + at from - add-commands ;

\ The picture of a window that the kernel draws. One list is enough for all of them, as each is added to the canvas
\ at once. It starts with the size that processes have. What does not fit is missing once, as the list then grows.
0 value window-list-start  0 value window-list-bytes
: grow-window-list ( -- )
  window-list-bytes 2* picture-bytes max { bytes | new }
  bytes 4096 / pages to new  new 0= if exit then
  window-list-bytes if window-list-start window-list-bytes 4096 / free-pages then
  new to window-list-start  bytes to window-list-bytes ;
: use-window-list ( -- )
  window-list-bytes 0= if grow-window-list  window-list-bytes 0= abort" there is not enough memory" then
  0 other-area canvas-pixels !
  window-list-start other-area list-start !  window-list-start other-area list-end !
  window-list-start window-list-bytes + longest-command - other-area list-limit !  switch-lists ;
: draw-window ( i*x xt -- j*x full? ) \ runs the word, and adds its picture to the canvas
  alone use-window-list { word | scale thrown length full? }
  screen-scale to scale
  word catch to thrown
  true from-canvas  list-text to length drop  area list-end @ area list-limit @ u< 0= to full?
  false from-canvas  thrown throw
  \ With another scale, the picture could go over the edges of the canvas.
  screen-scale scale = if window-list-start length 0 add-picture then
  full? if grow-window-list then  full? ;

\ ---- The driver. If there is none, the computer has no screen, and nothing uses the words above.
: take-screen ( server -- ) graphics-driver if drop exit then  to graphics-driver make-list ;
' take-screen s" screen" driver-jobs add-name

export canvas show add-picture draw-window to-canvas from-canvas
