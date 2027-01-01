\ A question to the user, in a window in front of all others. While it is open, nothing else
\ gets keys or clicks. ASK, in stop.fs, opens it and waits.
\
\ If the answer needs the name of a file, there is a field for it, and a list to choose from. The field also
\ takes a query, for which the list then shows the files.

240 buffer: dialog-question
100 buffer: dialog-choices               \ with a | between them
max-path field: dialog-name
create dialog-path max-path 1+ allot     \ the same, with its folder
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
160 constant plain-height
plain-height fx-height + 48 + constant list-dialog-height
: dialog-height ( -- n ) dialog-named if list-dialog-height else plain-height then ;
0 0 dialog-columns text-width 32 + plain-height title-height + window: dialog-frame

: dialog-focus ( -- field ) dialog-named if dialog-name else dialog-frame then ;
: open-dialog ( -- )
  alone  dialog-height title-height + dialog-frame window-height !
  screen-width dialog-frame window-width @ - 2/ dialog-frame window-x !
  screen-height dialog-frame window-height @ - 2/ dialog-frame window-y !
  dialog-named if fx-query c@ if s" " go-to else refresh then then  0 dialog-path c!
  0 to menu-open  0 to open-bar  0 to dragged  -1 to dialog-choice
  focus to focus-before  true to dialog-open  2 to frames-due ;
: close-dialog ( -- )
  alone  false to dialog-open  focus-before to focus  2 to frames-due ;

\ For the other windows, the mouse counts as over this one, so they ignore it.
: hold-windows ( -- )
  dialog-open if dialog-frame to top-window  dialog-focus to focus then ;

: choice-button { x n | text length width -- x }
  n choice-text to length to text  length 2 + text-width to width
  text length x dialog-height 48 - width 32 button if n to dialog-choice then
  x width + 16 + ;

\ The list. Choosing an entry puts its name in the field, and those of folders end in a / or a
\ colon. Such a name in the field goes to the folder instead of closing the dialog.

create entry-label max-path 2 + allot
: selected-label ( -- text length )
  fx-selected fx-count < 0= if s" " exit then
  fx-selected fx-entry  dup fx-name max-path min entry-label place-text
  fx-folder? if fx-disks? if [char] : else [char] / then entry-label append-char then
  entry-label count ;
: take-entry ( -- ) selected-label dialog-name set-field ;
: go-to-typed ( name length -- )
  2dup selected-label text= if 2drop fx-selected fx-entry enter-folder exit then
  2dup last-char [char] / = if 1- then
  2dup [char] : scan nip if go-to else path-to go-to then ;
: accept-name ( -- )
  dialog-name field-text dup if 2dup last-char dup [char] / = swap [char] : = or else false then
  if go-to-typed  dialog-name clear-field exit then
  \ Without a folder, it is in the one that is shown.
  dup 0<> fx-disks? 0= and if 2dup [char] : scan nip 0= if path-to then then
  dialog-path place-text  0 to dialog-choice ;

\ If nothing was found, the query stays in the field, so that it can be changed.
: find-typed ( -- ) dialog-name field-text search-for  fx-count if dialog-name clear-field then ;
: dialog-key ( -- ) \ those that are for the list
  ui-key 0= if exit then  fx-quiet
  ui-key key-find = if 0 to ui-key find-typed exit then
  ui-key list-key if take-entry 0 to ui-key exit then
  ui-key key-backspace = dialog-name field-text nip 0= and if go-up 0 to ui-key then ;
false value name-chosen                  \ in this frame
: draw-file-part ( -- )
  ['] dialog-key try  false to name-chosen
  fx-title 16 54 label
  s" Up" fx-columns text-width 72 + 78 100 32 button if ['] go-up try dialog-name clear-field then
  s" Find" fx-columns text-width 72 + 118 100 32 button if ['] find-typed try then
  66 +to origin-y  true draw-list if take-entry then  -66 +to origin-y
  dialog-name 16 fx-height 92 + dialog-columns text-width text-field if true to name-chosen then
  fx-status count 16 fx-height 132 + label
  fx-open-next if false to fx-open-next take-entry true to name-chosen then ;
: finish-name ( -- ) ['] accept-name try ;

\ A key may have been passed on to the command before that asked. Only the first task asks, so it is for the dialog.
: earlier-key ( -- )
  passed-key ?dup if  ui-key if ui-key pass-key then  to ui-key then ;

: draw-dialog ( -- )
  dialog-open 0= if exit then
  earlier-key
  s" Question" dialog-frame window
  dialog-question count
  2dup dialog-columns min 16 14 label
  dialog-columns /string 0 max dialog-columns min 16 34 label
  ui-key key-escape = if last-choice to dialog-choice  0 to ui-key then
  dialog-named if draw-file-part else
    ui-key key-enter = if 0 to dialog-choice then  0 to ui-key
  then
  16 choice-count 0 do i choice-button loop drop
  dialog-named if
    \ The first button is the same as Enter.
    dialog-choice 0= if -1 to dialog-choice true to name-chosen then
    name-chosen if finish-name then
  then
  closed if last-choice to dialog-choice  false to closed then ;
