\ An interface in a process. The words of this folder keep their state in values, of which a
\ process has a copy, so they work there as they are. What has to be the same on both sides is
\ copied to the process before it draws a window, and some of it back afterwards. The kernel only
\ compares and adds these numbers, so wrong ones are harmless.

64 8 table: shared-place                 \ n -- address: where the address of this value is
0 value shared-count
: add-shared ( address -- ) shared-count ['] shared-place need-entry !  1 +to shared-count ;
: both ( "name" -- ) ' >body add-shared ;
6 constant changeable-count              \ the first ones, which a window can change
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
  area area-width add-shared  area area-height add-shared  \ what BOX and DRAW-TEXT cut off
shared-count constant system-values
\ Applications add those of their own that change in the kernel. A process only gets them.
: publish ( "name" -- ) \ of a VALUE
  part-of-program  ' { new }
  shared-count system-values ?do
    new  i shared-place @ 0 >body -  replaces? if new >body  i shared-place !  unloop exit then
  loop
  new >body add-shared ;
: shared-value ( n -- address ) shared-place @ ;

\ One value of the process, by the address that it has in both
variable passing
: send-value ( n address process -- )
  { address process }  passing !  passing address 8 process copy-to-process ;
: get-value ( address process -- n )
  { address process }  address passing 8 process copy-from-process  passing @ ;

\ A process only has the values that had been published when it began, and its own list says which.
: has-shared? { n process -- flag }
  n system-values < if true exit then
  n ['] shared-count >body process get-value < 0= if false exit then
  n shared-place process get-value  n shared-value = ;
: share-values { process -- }
  shared-count 0 ?do
    i process has-shared? if i shared-value dup 8 process copy-to-process then
  loop ;

\ Drawing in a process. The machine code of BOX and DRAW-TEXT works there on a picture of its own.
\ In a process that has none, they are services and draw on the canvas or the screen.

: new-picture ( -- ) picture-bytes 4096 / pages dup 0= abort" there is not enough memory" begin-picture ;
: draws-itself { process -- } \ on a picture, or on a canvas of its own
  ['] box process no-service  ['] draw-text process no-service ;
: give-picture { process -- } \ to one that is going to draw a window
  process draws-itself  0 0 ['] new-picture process in-process ;
: draw-picture-of ( xt -- ) clear-picture execute ;

\ For a window that has more to do than to wait for the next input
0 0 service frame-soon
0 0 service redraw-soon

\ What reaches the keys and the clipboard

1 0 service pass-key
: clip!-for ( text length -- ) borrow clip! ;
0 1 service clip-size
2 0 ' clip!-for service-by clip!
: clip@-for ( address size -- length )
  clip-length min  tuck clipboard -rot to-caller ;
2 1 ' clip@-for service-by clip@
: transcript-for ( line -- text length ) transcript answer ;
1 2 ' transcript-for service-by transcript
0 1 service transcript-newest
1 1 service transcript-continues?

export publish
