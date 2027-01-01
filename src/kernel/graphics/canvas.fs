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
  undisturbed { scale | old new -- }
  area canvas-pixels @ to old
  old if scale new-canvas to new then
  scale use-scale  clear-list  true to redraw
  old if new area canvas-pixels !  old unshare-memory then
  scale set-console-scale ;

\ ---- Pictures of processes (common/graphics/pictures.fs)

: add-commands { address length -- }
  area list-end @ length + area list-limit @ > if paint-list then
  address area list-end @ length move  length area list-end +! ;
\ If the process does not have the memory any more, the image is left out. That can happen to a window that is late,
\ as its last picture stays.
: copy-image { command process -- }
  paint-list
  command image-source @  command image-row @
  command command-x l@ command command-y l@ canvas-place  area canvas-row @
  command command-width l@ 4 *  command command-height l@  process copy-rows drop ;
: add-picture ( address length process -- ) \ one that is valid
  alone { address length process | at from }
  begin at length < while
    address at +  dup command-length l@ image-length = if
      address from + at from - add-commands  dup process copy-image
      command-size l@ +to at  at to from
    else command-size l@ +to at then
  repeat
  address from + at from - add-commands ;

\ ---- The driver. If there is none, the computer has no screen, and nothing uses the words above.
: take-screen ( server -- ) graphics-driver if drop exit then  to graphics-driver make-list ;
' take-screen s" screen" driver-jobs add-name

export canvas show add-picture
