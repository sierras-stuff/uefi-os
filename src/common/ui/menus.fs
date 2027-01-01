\ The items of a menu can be a list. An item either runs a word or stands for a key, whose name
\ comes after a |. MENU-ITEMS (user/ui/menus.fs) draws them, and gives the key of a chosen one to the word PRESS.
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

export items: runs: presses:
