\ The order of the windows, from the bottom to the top.

structure
  cell: layer-window                     \ its number
  cell: layer-asked                      \ the last request to bring it to the top that was followed
end-structure layer-size
16 layer-size table: layer
0 value layer-count

: find-layer ( window -- n | -1 )
  layer-count 0 ?do dup i layer layer-window @ = if drop i unloop exit then loop drop -1 ;
: add-layer { window | new -- }
  layer-count ['] layer need-entry to new
  window new layer-window !  0 new layer-asked !  1 +to layer-count ;
: drop-layer ( n -- )
  -1 +to layer-count
  layer-count swap ?do i 1+ layer i layer layer-size move loop ;
: raise-layer { n | window asked -- }
  n layer layer-window @ to window  n layer layer-asked @ to asked
  n drop-layer  window add-layer  asked layer-count 1- layer layer-asked ! ;

\ What programs want: windows that are new or gone, and those that have to come to the top. Requests are numbered, and the
\ oldest one comes first.
: drop-closed ( -- )
  layer-count begin dup while 1- dup layer layer-window @ window-asked 0< if dup drop-layer then repeat drop ;
: add-new ( -- )
  open-count 0 ?do i open-window-number dup find-layer 0< if add-layer else drop then loop ;
: next-request { | found oldest asked -- n | -1 }
  -1 to found
  layer-count 0 ?do
    i layer layer-window @ window-asked to asked
    asked i layer layer-asked @ >  found 0< asked oldest < or and if i to found  asked to oldest then
  loop found ;
: follow-windows ( -- )
  drop-closed add-new
  begin next-request dup 0< 0= while
    dup layer dup layer-window @ window-asked swap layer-asked !  raise-layer
  repeat drop ;

\ Pressing the mouse on a window brings it to the top, after all of them have been drawn. Its menu bar counts as well.
: pressed-now? ( -- flag )
  mouse-pressed press-window 0<> and
  press-window current-window = press-window current-window 1+ = or and ;
: draw-windows { | pressed -- }
  -1 to pressed
  layer-count 0 ?do
    i layer layer-window @  i 1+ layer-count =  draw-open-window
    if pressed-now? if i to pressed then then
  loop
  pressed 0< 0= if  pressed layer layer-window @ window-used  pressed raise-layer then ;
