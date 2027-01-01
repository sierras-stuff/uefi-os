\ Buttons, checkboxes, sliders and similar widgets. Positions are relative to the window that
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
: checkbox { text length flag x y -- }
  x y length text-width 32 + 24 place
  clicked? if flag @ 0= flag ! then
  edge-colour rx ry 24 24 box
  field-colour rx 1+ ry 1+ 22 22 box
  flag @ if accent-colour rx 6 + ry 6 + 12 12 box then
  text length text-colour rx 32 + ry 4 + draw-text ;

\ Dragging it sets the variable to a number from 0 to max.
: slider { number limit x y width -- }
  x y width 24 place
  held? if mouse-x rx - 0 max rw 1- min  limit rw 1- */ number ! then
  edge-colour rx ry 10 + rw 4 box
  accent-colour  number @ limit min 0 max  rw 12 - limit */ rx +  ry 12 24 box ;

\ A vertical scroll bar for a list of which only some lines are visible. The
\ variable is the number of lines above the visible ones.
: scrollbar { above lines visible x y height | thumb range -- }
  x y 16 height place
  rh visible  lines visible max  */ 20 max rh min to thumb     \ height of the part that moves
  lines visible - 0 max to range         \ highest value of the variable
  held? if
    mouse-y ry - thumb 2/ - 0 max  range rh thumb - 1 max */  range min above !
  then
  field-colour rect box  edge-colour rect frame
  accent-colour rx 2 +
  above @ 0 max range min  rh thumb - range 1 max */ ry +  12 thumb box ;

\ Shows how far n is on the way to max.
: progress { n limit x y width -- }
  x y width 16 place
  field-colour rect box
  accent-colour rx ry  n 0 max limit min rw limit */  16 box
  edge-colour rect frame ;

export label button checkbox slider scrollbar progress
