\ The pictures of the windows on the canvas of the desktop (user/ui/canvas.fs). The kernel has checked them, and leaves one at a
\ time (kernel/graphics/canvas.fs).

: paint-commands { address length | start -- } \ without the list of the canvas, for more than fits there
  paint-list  area list-start @ to start
  address area list-start !  address length + area list-end !  paint-list
  start area list-start !  start area list-end ! ;
: add-commands { address length -- }
  length list-bytes longest-command - > if address length paint-commands exit then
  area list-end @ length + area list-limit @ > if paint-list then
  address area list-end @ length move  length area list-end +! ;
\ The kernel copies the pixels of an image to the canvas, so everything before it has to be there already.
: add-picture { address length | at from -- }
  begin at length < while
    address at +  dup command-length l@ image-length = if
      address from + at from - add-commands  paint-list  at area canvas-pixels @ copy-image
      command-size l@ +to at  at to from
    else command-size l@ +to at then
  repeat
  address from + at from - add-commands ;

memory: window-picture
: add-window-picture ( -- ) \ the one that the kernel has drawn last, which can have changed the scale
  fit-canvas  picture-length { length }
  length 0= if exit then
  length window-picture need-memory  dup length copy-picture if length add-picture else drop then ;
