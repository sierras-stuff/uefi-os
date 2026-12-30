\ A question to the user, in a window in front of all others. While it is open, nothing else
\ gets keys or clicks. ASK, in stop.fs, opens it and waits.

240 buffer: dialog-question
100 buffer: dialog-choices               \ with a | between them
255 field: dialog-name
false value dialog-named                 \ whether there is a field for a name
false value dialog-open
-1 value dialog-choice                   \ -1 until there is one
0 value focus-before

: choice-count ( -- n ) dialog-choices count [char] | count-char 1+ ;
: last-choice  ( -- n ) choice-count 1- ;
: choice-text  ( n -- text length )
  dialog-choices count rot 0 ?do [char] | scan 1 /string loop
  2dup [char] | scan nip - ;

56 constant dialog-columns
160 constant dialog-height
0 0 dialog-columns text-width 32 + dialog-height title-height + window: dialog-frame

: dialog-focus ( -- field ) dialog-named if dialog-name else dialog-frame then ;
: open-dialog ( -- )
  alone  screen-width dialog-frame window-width @ - 2/ dialog-frame window-x !
  screen-height dialog-frame window-height @ - 2/ dialog-frame window-y !
  0 to menu-open  0 to dragged  -1 to dialog-choice
  focus to focus-before  true to dialog-open  2 to frames-due ;
: close-dialog ( -- )
  alone  false to dialog-open  focus-before to focus  2 to frames-due ;

\ The other windows believe that the mouse is over this one, so they ignore it.
: hold-windows ( -- )
  dialog-open if dialog-frame to top-window  dialog-focus to focus then ;

: choice-button ( x n -- x )
  dup >r choice-text  dup 2 + text-width >r            \ x text length
  2 pick dialog-height 48 - r@ 32 button
  r> swap if r@ to dialog-choice then  r> drop  + 16 + ;
: draw-dialog ( -- )
  dialog-open 0= if exit then
  s" Question" dialog-frame window
  dialog-question count
  2dup dialog-columns min 16 14 label
  dialog-columns /string 0 max dialog-columns min 16 34 label
  ui-key key-escape = if last-choice to dialog-choice  0 to ui-key then
  dialog-named if
    dialog-name 16 64 dialog-columns text-width text-field if 0 to dialog-choice then
  else
    ui-key key-enter = if 0 to dialog-choice then  0 to ui-key
  then
  16 choice-count 0 do i choice-button loop drop
  closed if last-choice to dialog-choice  false to closed then ;
