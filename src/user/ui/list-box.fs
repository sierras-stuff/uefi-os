\ A list of texts that can be longer than its place. The wheel and the bar at its right move it, and a click chooses a line.

structure
  cell: list-top                         \ the number of the first visible line
  cell: list-chosen                      \ -1 for none
end-structure list-state
: limit-top { state count rows -- } state list-top @  count rows - min  0 max  state list-top ! ;
: show-chosen { state rows | n -- } \ moves the list so that the chosen line is visible
  state list-chosen @ to n  n 0< if exit then
  n state list-top @ min  n rows - 1+ max  state list-top ! ;
\ NAME: n -- text length. CLICKED? is true if a line has just been chosen.
: list-box { count rows x y width name state | n clicked? columns -- clicked? }
  x y width 24 - rows line-height * place
  hover? if wheel 3 * state list-top +! then  state count rows limit-top
  hover? mouse-pressed and if
    mouse-y ry - line-height / state list-top @ + to n  n count < if n state list-chosen !  true to clicked? then
  then
  false pane
  width 24 - char-size / to columns
  rows 0 ?do
    state list-top @ i + to n
    n count < if
      n state list-chosen @ = if selection-colour  origin-x x + 4 -  origin-y y + i line-height * +  width 16 - line-height box then
      n name execute columns min  x  y i line-height * + 2 +  label
    then
  loop
  count rows > if state list-top count rows  x width + 12 -  y 2 -  rows line-height * 4 + scrollbar then
  clicked? ;
\ For the keys Up and Down
: move-chosen { key count state -- used? }
  key key-up = key key-down = or 0= if false exit then
  state list-chosen @ key key-up = if 1- else 1+ then  count 1- min 0 max  state list-chosen !  true ;

export list-top list-chosen list-state show-chosen list-box move-chosen
