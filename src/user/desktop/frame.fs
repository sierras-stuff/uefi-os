\ What a frame consists of

: draw-desktop ( -- )
  bar-height to top-edge
  menu-open ui-key key-escape = and if 0 to menu-open  0 to ui-key then
  follow-question hold-windows
  begin-windows follow-windows draw-windows end-windows
  draw-dialog draw-menu-bar ;

\ What the process does for each frame, in the loop of RUN-FRAMES (user/ui/frames.fs)
: desktop-frame ( -- ) draw-background draw-desktop end-frame ;

\ When the process starts. It has copies of the variables of the kernel, which tests may have changed.
: begin-desktop ( -- )
  0 to layer-count  0 to state-count  0 to menu-open  0 to shown-question  false to dialog-open  fx-init  begin-canvas
  0 to own-background  0 to own-change ;
