\ What a frame consists of

: draw-desktop ( -- )
  bar-height to top-edge
  menu-open ui-key key-escape = and if 0 to menu-open  0 to ui-key then
  follow-question hold-windows
  begin-windows follow-windows draw-windows end-windows
  draw-dialog draw-menu-bar ;
' draw-desktop to desktop-word
