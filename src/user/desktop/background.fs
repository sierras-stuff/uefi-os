\ The picture behind the windows, or a plain colour. This is a copy of what the kernel has (kernel/gui/background.fs).

0 value own-background  0 value own-wide  0 value own-high  0 value own-change
: drop-own ( -- )
  own-background if own-background own-wide own-high * 4 * file-pages free-pages then  0 to own-background ;
: follow-background { | change width height -- }
  background-state to height to width to change
  change own-change = if exit then
  drop-own  change to own-change  width to own-wide  height to own-high
  width 0= if exit then
  width height * 4 * file-pages pages to own-background
  own-background 0= if exit then         \ The plain colour needs no memory.
  own-background width height * 4 * copy-background 0= if drop-own  0 to own-change then ;
: copy-row ( n -- ) own-wide *  dup 4 * own-background +  swap 4 * area canvas-pixels @ +  own-wide 4 * move ;
: draw-background ( -- )
  fit-canvas clear-list follow-background
  own-background 0<>  own-wide screen-width = and  own-high screen-height = and if
    own-high 0 ['] copy-row shared-loop
  else desktop-colour 0 0 screen-width screen-height box then ;
