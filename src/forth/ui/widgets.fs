\ Buttons, checkboxes, sliders and the like. Positions are relative to the window that
\ they are in.

: label ( text length x y -- )
  origin-y + swap origin-x + swap text-colour -rot draw-text ;

: centred ( text length colour -- ) \ draws in the middle of the rectangle
  over text-width rw swap - 2/ rx +
  rh char-size - 2/ ry + draw-text ;

: button ( text length x y width height -- clicked? )
  place
  held? hover? and if pressed-colour else
  hover? if hover-colour else button-colour then then rect box
  edge-colour rect frame
  text-colour centred
  clicked? ;

\ The edge of what gets the typed keys is brighter, and its cursor blinks.
: edge-of ( focused? -- colour ) if accent-colour else edge-colour then ;
: blink?  ( -- flag ) uptime 500 / 1 and 0= ;
\ The background of a text or list with several lines, a little larger than the rectangle
: pane ( focused? -- )
  field-colour rx 6 - ry 2 - rw 12 + rh 4 + box
  edge-of rx 6 - ry 2 - rw 12 + rh 4 + frame ;

\ Clicking it switches the variable between true and false.
: checkbox ( text length variable x y -- )
  3 pick text-width 32 + 24 place
  clicked? if dup @ 0= over ! then
  edge-colour rx ry 24 24 box
  field-colour rx 1+ ry 1+ 22 22 box
  @ if accent-colour rx 6 + ry 6 + 12 12 box then
  text-colour rx 32 + ry 4 + draw-text ;

\ Dragging it sets the variable to a number from 0 to max.
: slider ( variable max x y width -- )
  24 place
  held? if
    mouse-x rx - 0 max rw 1- min over rw 1- */ 2 pick !
  then
  edge-colour rx ry 10 + rw 4 box
  swap @ over min 0 max swap rw 12 - swap */
  accent-colour swap rx + ry 12 24 box ;

\ A vertical scroll bar for a list of which only some lines are visible. The
\ variable is the number of lines above the visible ones.
0 value bar-thumb                        \ height of the part that moves
0 value bar-range                        \ highest value of the variable
: scrollbar ( variable lines visible x y height -- )
  16 swap place
  2dup swap over max rh -rot */ 20 max rh min to bar-thumb
  - 0 max to bar-range
  held? if
    mouse-y ry - bar-thumb 2/ - 0 max
    bar-range rh bar-thumb - 1 max */ bar-range min over !
  then
  field-colour rect box  edge-colour rect frame
  @ 0 max bar-range min  rh bar-thumb - bar-range 1 max */ ry +
  accent-colour swap rx 2 + swap 12 bar-thumb box ;

\ Shows how far n is on the way to max.
: progress ( n max x y width -- )
  16 place
  field-colour rect box
  >r 0 max r@ min rw r> */
  accent-colour rx ry 3 pick 16 box drop
  edge-colour rect frame ;
