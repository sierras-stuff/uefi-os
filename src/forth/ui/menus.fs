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
    rx to item-x  ry bar-height + to item-y  pressed-colour rect box
  else hover? if hover-colour rect box then then
  text length text-colour centred  open ;

\ Letting go of the mouse chooses. The second text is the key that does the same, or empty.
: menu-item { text length key size | over? -- chosen? }
  item-x item-y item-width row-height rect!  row-height +to item-y
  mouse-x mouse-y inside? if
    menu-window to top-so-far  top-window menu-window = to over?
  then
  over? if hover-colour else field-colour then rect box
  edge-colour rx ry 1 rh box  edge-colour rx rw + 1- ry 1 rh box
  edge-colour rx ry rh + rw 1 box        \ the next item covers this
  text length text-colour rx char-size + ry 4 + draw-text
  key size text-colour rx rw + char-size - size text-width - ry 4 + draw-text
  over? mouse-released and dup if 0 to open-bar then ;

\ The items of a menu can be a list. An item either runs a word or stands for a key, whose name
\ comes after a |. MENU-ITEMS draws them, and gives the key of a chosen one to the word PRESS.
\
\   items: edit-items
\     key-undo     presses: Undo|Ctrl-Z
\     ' select-all runs: Select all

structure
  cell: choice-word                      \ or 0
  cell: choice-key
  24 bytes: choice-text
  16 bytes: choice-shortcut
end-structure choice-size
0 value last-items                       \ the list that gets the next item
: items: ( "name" -- ) create here to last-items 0 , ;
: add-item ( xt key "text|shortcut" -- )
  here { word key item -- }
  choice-size allot  item choice-size erase
  word item choice-word !  key item choice-key !
  10 parse [char] | split  23 min item choice-text place-text  15 min item choice-shortcut place-text
  1 last-items +! ;
: runs:    ( xt "text" -- ) 0 add-item ;
: presses: ( key "text|shortcut" -- ) 0 swap add-item ;

: menu-items { items press | item -- } \ PRESS: key --
  items cell+ to item
  items @ 0 ?do
    item choice-text count item choice-shortcut count menu-item if
      item choice-word @ ?dup if execute else item choice-key @ press execute then
    then
    choice-size +to item
  loop ;

public menu-bar menu menu-item items: runs: presses: menu-items
