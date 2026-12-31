\ An interface in a process. The words of this folder keep their state in values, of which a
\ process has a copy, so they work there as they are. What has to be the same on both sides is
\ copied to the process before it draws a window, and some of it back afterwards. The kernel only
\ compares and adds these numbers, so wrong ones are harmless.

: both ( "name" -- ) ' >body , ;
6 constant changeable-count              \ the first ones, which a window can change
create shared-values
  both focus  both dragged  both drag-x  both drag-y  both press-x  both press-y
  both ui-key  both top-so-far  both closed  both current-window
  both mouse-x  both mouse-y  both mouse-down  both mouse-pressed
  both mouse-released  both wheel  both top-window  both press-window  both top-edge
  both origin-x  both origin-y
  both window-colour  both title-colour  both title-text-colour  both text-colour
  both edge-colour  both field-colour  both button-colour  both hover-colour
  both pressed-colour  both accent-colour  both selection-colour
  both disk-changes  both data-drive
  both screen-width  both screen-height  both screen-scale
  area area-width ,  area area-height ,  \ what BOX and DRAW-TEXT cut off
here shared-values - 8 / constant shared-count
: shared-value ( n -- address ) cells shared-values + @ ;

: share-values ( process -- )
  shared-count 0 ?do i shared-value dup 8 3 pick copy-to-process loop drop ;
\ One value of the process, by the address that it has in both
variable passing
: send-value ( n address process -- )
  { address process }  passing !  passing address 8 process copy-to-process ;
: get-value ( address process -- n )
  { address process }  address passing 8 process copy-from-process  passing @ ;

\ Drawing in a process. The machine code of BOX and DRAW-TEXT works there on a picture of its own.
\ In a process that has none, they are services and draw on the canvas or the screen.

: new-picture ( -- ) picture-bytes 4096 / pages dup 0= abort" there is not enough memory" begin-picture ;
: give-picture { process -- } \ to one that is going to draw a window
  ['] box process no-service  ['] draw-text process no-service
  0 0 ['] new-picture process in-process ;
: draw-picture-of ( xt -- ) clear-picture execute ;

5 0 service box
: draw-text-for ( text length colour x y -- )
  >r >r >r borrow r> r> r> draw-text ;
5 0 ' draw-text-for service-by draw-text

\ For a window that has more to do than to wait for the next input
0 0 service frame-soon

\ What reaches the keys and the clipboard

\ A process that waits for a key with IN-PROCESS lets no task run, so the driver needs a turn here.
: key?-for ( -- flag ) attend-drivers key? ;
: key-for ( -- char ) key?-for if key else not-yet then ;
0 1 ' key?-for service-by key?
0 1 ' key-for service-by key
1 0 service pass-key
: clip!-for ( text length -- ) borrow clip! ;
2 0 ' clip!-for service-by clip!
: clip@-for ( address size -- length )
  clip-length min  tuck clipboard -rot to-caller ;
2 1 ' clip@-for service-by clip@
: transcript-for ( line -- text length ) transcript answer ;
1 2 ' transcript-for service-by transcript
