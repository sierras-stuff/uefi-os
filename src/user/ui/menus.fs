\ Menus in a window, below its title. Like buttons, they are drawn by words that return whether
\ something was chosen. Draw them last, as an open menu lies over the rest of the window:
\
\   600 menu-bar
\   s" File" menu if
\     s" Save" s" Ctrl-S" menu-item if save-it then
\   then

28 constant bar-height
24 constant row-height
24 text-width constant item-width
0 value item-wide                        \ the width of those that are drawn now

0 value open-title                       \ which of its menus, from 1
false value was-open                     \ whether it was open before the mouse was pressed
0 value title-x  0 value title-number    \ of the next menu in the bar
0 value item-x   0 value item-y          \ of the next item

\ An open menu acts like a window on top of its own, so what is below does not react to the
\ mouse. This stands for it. No window has an odd address.
: menu-window ( -- window ) current-window 1+ ;

: begin-menus ( -- )
  0 to title-number  open-bar current-window = to was-open
  was-open if
    ui-key key-escape = if 0 to ui-key 0 to open-bar then
    mouse-pressed press-window menu-window <> and if 0 to open-bar then
  then ;
: menu-bar ( width -- )
  0 0 rot bar-height place
  window-colour rect box  edge-colour rx ry rh + 1- rw 1 box
  0 to title-x  begin-menus ;

\ Pressing the title of the open menu closes it. Moving to another title with the button held
\ opens that. Without the button, a menu that opened this way would close again at the click.
: menu { text length | open -- open? }
  1 +to title-number
  title-x 0 length 2 + text-width bar-height 1- place  rw +to title-x
  hover? if
    mouse-pressed if
      was-open open-title title-number = and 0= if current-window to open-bar  title-number to open-title then
    then
    open-bar current-window = mouse-down and if title-number to open-title then
  then
  open-bar current-window = open-title title-number = and to open
  open if
    rx to item-x  ry bar-height + to item-y  item-width to item-wide  pressed-colour rect box
  else hover? if hover-colour rect box then then
  text length text-colour centred  open ;

\ Letting go of the mouse chooses. The second text is the key that does the same, or empty.
: menu-item { text length key size | over? -- chosen? }
  item-x item-y item-wide row-height rect!  row-height +to item-y
  mouse-x mouse-y inside? if
    menu-window to top-so-far  top-window menu-window = to over?
  then
  over? if hover-colour else field-colour then rect box
  edge-colour rx ry 1 rh box  edge-colour rx rw + 1- ry 1 rh box
  edge-colour rx ry rh + rw 1 box        \ the next item covers this
  text length text-colour rx char-size + ry 4 + draw-text
  key size text-colour rx rw + char-size - size text-width - ry 4 + draw-text
  over? mouse-released and dup if 0 to open-bar then ;

\ The items of a list (common/ui/menus.fs)
: menu-items { items press | item -- } \ PRESS: key --
  items cell+ to item
  items @ 0 ?do
    item choice-text count item choice-shortcut count menu-item if
      item choice-word @ ?dup if execute else item choice-key @ press execute then
    then
    choice-size +to item
  loop ;

\ ---- Drop-down lists. Each shows the current choice, and a press opens the list of all. It lies over the rest of the window, so
\ the word that draws its items with MENU-ITEM has to wait until DRAW-OPEN-LIST. A window has either a menu bar or these.
\
\   begin-lists
\   s" Blue" 20 60 200 ['] colour-items drop-down drop
\   draw-open-list

0 value list-word                        \ of the open one, or 0
0 value list-height                      \ when it was drawn last
0 value list-bottom                      \ the lower edge of what it belongs to
: begin-lists ( -- ) 0 to list-word  begin-menus ;
: draw-arrow { x y -- } 6 0 do text-colour  x i +  y i +  12 i 2* - 1 box loop ;
: drop-down { text length x y width items | open -- open? }
  1 +to title-number
  x y width 28 place
  hover? mouse-pressed and if
    was-open open-title title-number = and 0= if current-window to open-bar  title-number to open-title  0 to list-height then
  then
  open-bar current-window = open-title title-number = and to open
  hover? open 0= and if hover-colour else field-colour then rect box  open edge-of rect frame
  text length width 44 - char-size / 0 max min  text-colour rx 8 + ry 6 + draw-text
  rx rw + 22 - ry 12 + draw-arrow
  open if items to list-word  rx to item-x  ry rh + to item-y  ry rh + to list-bottom  rw to item-wide then
  open ;
\ A list that does not fit below is moved up. How high it is follows from the frame before.
: draw-open-list ( -- )
  list-word 0= if exit then
  list-bottom list-height +  screen-height -  0 max  list-bottom swap - top-edge max  to item-y
  item-y list-word execute  item-y swap -  dup list-height <> if frame-soon then to list-height ;

export menu-bar menu menu-item menu-items begin-lists drop-down draw-open-list
