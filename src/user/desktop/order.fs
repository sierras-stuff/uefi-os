\ The order of the windows, from the bottom to the top.

structure
  cell: layer-window                     \ its number
  cell: layer-asked                      \ the last request to bring it to the top that was followed
end-structure layer-size
16 layer-size table: layer
0 value layer-count

: find-layer ( window -- n | -1 )
  layer-count 0 ?do dup i layer layer-window @ = if drop i unloop exit then loop drop -1 ;
: add-layer { window asked | new -- } \ ASKED is the last request that has been followed
  layer-count ['] layer need-entry to new
  window new layer-window !  asked new layer-asked !  1 +to layer-count ;
: drop-layer ( n -- )
  -1 +to layer-count
  layer-count swap ?do i 1+ layer i layer layer-size move loop ;
: raise-layer { n | window asked -- }
  n layer layer-window @ to window  n layer layer-asked @ to asked
  n drop-layer  window asked add-layer ;

\ What the kernel knows about the open windows. One message has all of it, as each takes some time.
memory: state-memory  0 value states  0 value state-count
: read-states ( -- )
  begin
    state-count 1+ state-size * state-memory need-memory to states
    states state-count 1+ window-states  dup state-count 1+ <=  swap to state-count
  until ;
: nth-state ( n -- state ) state-size * states + ;
: state-of ( window -- state | 0 )
  state-count 0 ?do dup i nth-state state-window @ = if drop i nth-state unloop exit then loop drop 0 ;
: asked-for ( n -- request ) layer layer-window @ state-of state-asked @ ;

\ What programs want: windows that are new or gone, and those that have to come to the top. Requests are numbered, and the
\ oldest one comes first. So do new windows that were used first, as all of them are new to a desktop that has started again.
\ What they have asked for so far is already in this order.
: drop-closed ( -- )
  layer-count begin dup while 1- dup layer layer-window @ state-of 0= if dup drop-layer then repeat drop ;
: next-new { | found used -- window | 0 }
  state-count 0 ?do
    i nth-state state-window @ find-layer 0< if
      found 0=  i nth-state state-used @ used <  or if
        i nth-state state-window @ to found  i nth-state state-used @ to used
      then
    then
  loop found ;
: next-request { | found oldest asked -- n | -1 }
  -1 to found
  layer-count 0 ?do
    i asked-for to asked
    asked i layer layer-asked @ >  found 0< asked oldest < or and if i to found  asked to oldest then
  loop found ;
: follow-windows ( -- )
  read-states drop-closed
  begin next-new ?dup while dup state-of state-asked @ add-layer repeat
  begin next-request dup 0< 0= while  dup asked-for over layer layer-asked !  raise-layer  repeat drop ;

\ Pressing the mouse on a window brings it to the top, after all of them have been drawn. Its menu bar counts as well.
: pressed-now? ( -- flag )
  mouse-pressed press-window 0<> and
  press-window current-window = press-window current-window 1+ = or and ;
: draw-windows { | pressed -- }
  -1 to pressed
  layer-count 0 ?do
    i layer layer-window @  dup await-window  draw-open-window
    if pressed-now? if i to pressed then then
    add-window-picture follow-late
    closed if false to closed  i layer layer-window @ close-numbered then
  loop
  pressed 0< 0= if  pressed layer layer-window @ window-used  pressed raise-layer then ;
