\ An interface in a process. The words of this folder keep their state in values, of which a
\ process has a copy, so most work there as they are. What has to be the same on both sides is
\ copied before and after the process draws a window. The kernel only compares and adds these
\ numbers, so wrong ones are harmless.

: both ( "name" -- ) ' >body , ;
10 constant returned-values              \ the first ones, which a window can change
create shared-values
  both top-so-far  both ui-key  both focus  both closed  both current-window  both dragged
  both drag-x  both drag-y  both press-x  both press-y
  both mouse-x  both mouse-y  both mouse-down  both mouse-pressed
  both mouse-released  both wheel  both top-window  both press-window  both top-edge
  both origin-x  both origin-y
  both window-colour  both title-colour  both title-text-colour  both text-colour
  both edge-colour  both field-colour  both button-colour  both hover-colour
  both pressed-colour  both accent-colour  both selection-colour
here shared-values - 8 / constant shared-count

: share-values ( process -- )
  shared-count 0 ?do
    shared-values i cells + @ dup 8 3 pick copy-to-process
  loop drop ;
: take-values ( process -- )
  returned-values 0 ?do
    shared-values i cells + @ dup 8 3 pick copy-from-process
  loop drop ;

\ Runs a word in a process that draws a window.
: draw-in-process ( xt process -- )
  >r  r@ share-values
  0 0 rot r@ ['] in-process catch  r> take-values  throw ;

\ What reaches the screen, the keys and the clipboard

5 0 service box
: draw-text-for ( text length colour x y -- )
  >r >r >r borrow r> r> r> draw-text ;
5 0 ' draw-text-for service-by draw-text
0 1 service key?
0 1 service key
1 0 service pass-key
: clip!-for ( text length -- ) borrow clip! ;
2 0 ' clip!-for service-by clip!
: clip@-for ( address size -- length )
  clip-length min  tuck clipboard -rot to-caller ;
2 1 ' clip@-for service-by clip@
: transcript-for ( line -- text length ) transcript answer ;
1 2 ' transcript-for service-by transcript
