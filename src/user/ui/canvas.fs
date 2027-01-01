\ The canvas of a process that draws whole frames: that of the desktop, and one for the interface of a command (RUN-UI). The
\ process shares it with the driver of the screen (common/graphics/canvas.fs).

: begin-canvas ( -- ) \ The process starts with the addresses of the kernel, whose canvas is another one.
  true canvas-in-use !  true to redraw  make-list  screen-scale new-canvas ;
: begin-frame ( -- ) fit-canvas clear-list  desktop-colour 0 0 screen-width screen-height box ;
: end-frame ( -- ) fit-canvas  mouse-x mouse-y show-at ;
