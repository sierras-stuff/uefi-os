\ A canvas and its list, for those who draw whole frames: the process of the desktop, that of RUN-UI, and the kernel for commands
\ that use CANVAS. Each has its own, in memory that it shares with the driver of the screen (drivers/graphics/graphics.fs). The driver
\ draws the list on the canvas, and copies to the screen what has changed.

true value redraw                        \ whether something else may have changed the screen
0 value canvas-scale                     \ the SCREEN-SCALE that the canvas was made for
: shared-bytes ( n -- address ) 4095 + 4096 / graphics-driver share-pages ;
: make-list ( -- ) list-bytes shared-bytes list-bytes use-list ;
: new-canvas ( scale -- ) dup canvas-bytes shared-bytes area canvas-pixels !  to canvas-scale ;
\ After a change of the scale. What has been drawn in this frame is lost.
: fit-canvas ( -- )
  area canvas-pixels @ { old }
  old 0=  canvas-scale screen-scale = or if exit then
  screen-scale new-canvas  measure-area clear-list  true to redraw  old unshare-memory ;

: ask-show { x y -- result }
  area canvas-pixels @ screen-scale x y redraw list-text 7  here 0 graphics-show graphics-driver ask-with nip nip ;
: shared-again ( address bytes -- address ) \ the same contents in memory that the current driver has
  { old bytes | new }  bytes shared-bytes to new  old new bytes move  old unshare-memory  new ;
: renew-canvas ( -- ) \ for a driver that has started again
  area canvas-pixels @ canvas-scale canvas-bytes shared-again area canvas-pixels !
  list-text { old length }
  old list-bytes shared-again list-bytes use-list  length area list-end +!  true to redraw ;
: show-at { x y -- } \ the canvas, with the mouse pointer there
  x y ['] ask-show catch if 2drop unshared-canvas then
  if renew-canvas  x y ask-show abort" the driver of the screen does not work" then
  clear-list  false to redraw ;
