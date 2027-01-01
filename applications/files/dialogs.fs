\ The dialogs of the file explorer. They are small windows that its process draws after its own, and do not
\ block other work. One is open at a time.

224 90 fx-columns text-width 56 + fx-height bar-height + 80 + window: explorer-frame
0 0 0 0 window: fx-dialog-place
0 value fx-dialog                        \ the word that draws the open one, or 0
0 value fx-dialog-keys                   \ its word for keys that a field has no use for: key --
: open-fx-dialog ( xt keys -- )
  to fx-dialog-keys to fx-dialog  fx-quiet
  explorer-frame window-x @ 60 + fx-dialog-place window-x !
  explorer-frame window-y @ 110 + fx-dialog-place window-y ! ;
: close-fx-dialog ( -- ) 0 to fx-dialog  fx-quiet  fx-path to focus ;
: fx-dialog-window ( title length width height xt -- )
  >r title-height + fx-dialog-place window-height !  fx-dialog-place window-width !
  fx-dialog-place r> inner-window if close-fx-dialog then ;
: draw-fx-dialog ( -- )
  fx-dialog ?dup if execute then
  \ The desktop raises the window that was pressed. This one can have two.
  fx-dialog 0<> press-window fx-dialog-place = and if fx-dialog-place else explorer-frame then
  to current-window ;
: draw-message { text length y columns | cut -- } \ in two lines, if it is long
  length columns > 0= if text length 16 y label exit then
  columns to cut  begin cut 1 > if text cut + c@ bl <> else false then while -1 +to cut repeat
  text cut 16 y label
  text length cut 1+ /string columns min  16 y line-height + label ;

\ ---- Finding files

max-query field: fx-field
: find-files ( -- ) \ stays open if there are none, so that the query can be changed
  fx-field field-text search-for
  fx-count if fx-status count fx-label place-text  close-fx-dialog  fx-label count fx-say then ;
: find-contents ( -- )
  fx-field 16 16 592 dialog-field if find-files exit then
  s" Find" 16 60 100 32 button if find-files exit then
  s" Cancel" 126 60 128 32 button if close-fx-dialog exit then
  fx-status c@ if fx-status count else s" kind=text year>2020, or a name" then  106 36 draw-message ;
: draw-find ( -- ) s" Find files" 624 154 ['] find-contents fx-dialog-window ;
: find-keys ( key -- ) key-switch = if next-window 0 to ui-key then ;
: start-finding ( -- )
  ['] draw-find ['] find-keys open-fx-dialog
  fx-query count fx-field set-field  fx-field to focus ;
