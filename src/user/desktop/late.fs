\ Windows that take long. A frame does not wait for them, and then has the last picture that they have made. After a second, the
\ desktop draws over the title that the window does not respond, with an x that ends its process.

: last-rect ( -- ) \ of the picture that has been added last, as the current rectangle
  window-picture memory-at @ picture-length picture-rect rect! ;
: draw-notice { | width -- }
  rw to width  edge-colour rx ry width title-height box
  s" does not respond" width 40 - char-size / 0 max min  title-text-colour rx 8 + ry 8 + draw-text
  rx to origin-x  ry title-height + to origin-y
  s" x" width 28 - -28 24 24 button if true to closed then ;
\ The window did not say whether the mouse is there, so this has to find out.
: follow-late ( -- )
  picture-state in-time = if exit then
  last-rect  mouse-x mouse-y inside? if current-window to top-so-far then
  picture-state hung <> if exit then
  picture-length 0= if window-colour rect box  edge-colour rect frame then  draw-notice ;
