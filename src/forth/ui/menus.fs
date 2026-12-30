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

0 value open-bar                         \ the window whose menu is open, or 0
0 value open-title                       \ which of its menus, from 1
false value was-open                     \ whether it was open before the mouse was pressed
0 value title-x  0 value title-number    \ of the next menu in the bar
0 value item-x   0 value item-y          \ of the next item

\ An open menu acts like a window on top of its own, so what is below does not react to the
\ mouse. This stands for it. No window has an odd address.
: menu-window ( -- window ) current-window 1+ ;

: menu-bar ( width -- )
  0 0 rot bar-height place
  window-colour rect box  edge-colour rx ry rh + 1- rw 1 box
  0 to title-x  0 to title-number
  open-bar current-window = to was-open
  was-open if
    ui-key key-escape = if 0 to ui-key 0 to open-bar then
    mouse-pressed press-window menu-window <> and if 0 to open-bar then
  then ;

\ Pressing the title of the open menu closes it. Moving to another title with the button held
\ opens that. Without it, that would only confuse, as a click there would close it again.
: menu ( text length -- open? )
  1 +to title-number
  title-x 0 2 pick 2 + text-width bar-height 1- place  rw +to title-x
  hover? if
    mouse-pressed if
      was-open open-title title-number = and 0= if current-window to open-bar  title-number to open-title then
    then
    open-bar current-window = mouse-down and if title-number to open-title then
  then
  open-bar current-window = open-title title-number = and >r
  r@ if
    rx to item-x  ry bar-height + to item-y  pressed-colour rect box
  else hover? if hover-colour rect box then then
  text-colour centred  r> ;

\ Letting go of the mouse chooses. The second text is the key that does the same, or empty.
: menu-item ( text length key length -- chosen? )
  item-x item-y item-width row-height rect!  row-height +to item-y
  mouse-x mouse-y inside? dup if menu-window to top-so-far then
  top-window menu-window = and >r        \ text length key length
  r@ if hover-colour else field-colour then rect box
  edge-colour rx ry 1 rh box  edge-colour rx rw + 1- ry 1 rh box
  edge-colour rx ry rh + rw 1 box        \ the next item covers this
  dup text-width rx rw + swap - char-size -  text-colour swap ry 4 + draw-text
  text-colour rx char-size + ry 4 + draw-text
  r> mouse-released and dup if 0 to open-bar then ;

public menu-bar menu menu-item
