\ The loop of a process that draws whole frames: that of the desktop, and one for the interface of a command (RUN-UI). The kernel
\ passes on the keys and the mouse, and says when it is time for a frame (kernel/ui/frames.fs).

: take-input { key x y buttons turned | down -- }
  buttons 1 and 0<> to down  key to ui-key  turned to wheel
  down mouse-down 0= and to mouse-pressed  down 0= mouse-down and to mouse-released
  down to mouse-down  x to mouse-x  y to mouse-y
  mouse-pressed if x to press-x  y to press-y  top-window to press-window then ;
: begin-ui ( -- )
  0 to origin-x  0 to origin-y  0 to current-window
  top-so-far to top-window  0 to top-so-far
  0 to top-edge ;                        \ only the desktop has a menu bar
: run-frames { xt -- } \ until CLOSE-UI
  true to ui-running  begin next-input take-input  begin-ui  xt execute  ui-running 0= until ;

\ The interface of a command. Esc closes it, and so does the x of a window.
0 value whole-word
: draw-whole ( -- )
  ui-key key-escape = if close-ui then
  begin-frame  whole-word execute  closed if close-ui false to closed then  end-frame ;
: run-whole ( xt -- ) to whole-word  begin-canvas  ['] draw-whole run-frames ;
