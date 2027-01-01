\ The dialog that shows the attributes of a file and changes them. It stays with the file for which it was
\ opened, whatever is chosen in the list in the meantime.

create at-file max-path 1+ allot         \ whose attributes they are
31 field: at-name  255 field: at-value   \ what is typed

\ ---- The list, a copy of what the server has sent

4096 constant at-size                    \ An answer is shorter.
at-size buffer: at-texts                 \ names and values, each with its length in front
0 value at-used
\ The shortest attribute has a name and a value of one character.
at-size 4 / constant most-attributes
most-attributes 4 table: nth-at-place    \ where in AT-TEXTS
0 value at-count
-1 value at-selected                     \ or -1 if none is
variable at-top                          \ the first one that is visible
0 value at-changes                       \ DISK-CHANGES when the list was made
8 constant at-rows
42 constant at-columns

: add-text ( text length -- ) dup 1+ >r  at-texts at-used + place-text  r> +to at-used ;
: add-attribute { name length value size -- }
  at-used length + size + 2 + at-size >  at-count most-attributes = or if exit then
  at-used at-count nth-at-place l!  1 +to at-count
  name length add-text  value size add-text ;
: at-entry ( n -- name length value length ) nth-at-place l@ at-texts + count 2dup + count ;
: read-attributes ( -- )
  0 to at-used  0 to at-count  disk-changes to at-changes
  at-file count ['] add-attribute each-attribute ;
: at-place ( name length -- n | -1 ) \ in the list
  at-count 0 ?do 2dup i at-entry 2drop text= if 2drop i unloop exit then loop  2drop -1 ;

: at-select ( n -- ) \ the nearest that there is, and copies it to the fields
  at-count 1- min 0 max to at-selected
  at-top @ at-selected min  at-selected at-rows - 1+ max  at-top !
  at-count if at-selected at-entry at-value set-field at-name set-field then ;
: update-attributes ( -- ) \ after a change on a disk; what is typed stays
  ['] read-attributes try  at-selected at-count 1- min to at-selected ;

\ ---- Changing them

320 buffer: at-setting                   \ such as: kind="text"
0 value at-setting-length
create a-quote char " c,
: add-setting ( text length -- )
  tuck at-setting at-setting-length + swap move  +to at-setting-length ;
: check-attribute-name ( name length -- )
  dup 0= abort" an attribute needs a name"
  bounds ?do i c@ attribute-char? 0= abort" that is no name for an attribute" loop ;
: change-attribute { value length -- } \ the one that is named in the field
  at-name field-text check-attribute-name
  value length [char] " scan nip abort" a value cannot have quotes"
  0 to at-setting-length
  at-name field-text add-setting  s" =" add-setting
  a-quote 1 add-setting  value length add-setting  a-quote 1 add-setting
  at-setting at-setting-length at-file count set-attributes ;

: choose-named ( name length -- ) \ in the list of files, if it is there
  fx-count 0 ?do 2dup i fx-entry fx-name text= if i fx-select leave then loop 2drop ;
: follow-name ( -- ) \ The file has another name now.
  at-value field-text at-file place-text  refresh  at-file count choose-named ;
: remove-attribute ( -- )
  at-name field-text at-place 0< abort" there is no attribute of that name"
  s" " change-attribute  at-value clear-field  read-attributes  -1 to at-selected  s" removed" fx-say ;
: set-attribute ( -- )
  \ The server would remove it.
  at-value field-text nip 0= abort" an attribute needs a value"
  at-value field-text change-attribute
  at-name field-text s" name" text= if follow-name then
  read-attributes  at-name field-text at-place at-select  s" changed" fx-say ;
: new-attribute ( -- )
  at-name clear-field  at-value clear-field  -1 to at-selected  at-name to focus ;
: at-try ( xt -- ) fx-quiet try ;

\ ---- The dialog

: draw-attribute { n row | y -- }
  row line-height * 14 + to y
  n at-selected = if
    selection-colour origin-x 16 + y 2 - origin-y + at-columns text-width line-height box
  then
  n at-entry at-columns 15 - min 16 15 text-width + y label
  13 min 16 y label ;
: click-attribute ( -- )
  mouse-y ry - line-height / at-top @ +  dup at-count < if at-select at-value to focus else drop then ;
: draw-attributes ( -- )
  wheel-here ?dup if at-top @ + at-count at-rows - min 0 max at-top ! then
  at-top at-count at-rows at-columns text-width 28 + 10 at-rows line-height * 4 + scrollbar
  16 12 at-columns text-width at-rows line-height * place
  mouse-pressed hover? and if click-attribute then
  false pane
  at-rows 0 do i at-top @ + dup at-count < if i draw-attribute else drop then loop ;
: attributes-contents ( -- )
  disk-changes at-changes <> if update-attributes then
  draw-attributes
  s" Name" 16 196 label   at-name 112 188 512 dialog-field if at-value to focus then
  s" Value" 16 236 label  at-value 112 228 576 dialog-field if ['] set-attribute at-try then
  s" New" 16 272 84 32 button if fx-quiet new-attribute then
  s" Set" 110 272 84 32 button if ['] set-attribute at-try then
  s" Remove" 204 272 128 32 button if ['] remove-attribute at-try then
  fx-status count 316 at-columns draw-message ;
: draw-attributes-dialog ( -- )
  s" Attributes: " fx-label place-text  at-file count 28 min fx-label append-text
  fx-label count 730 364 ['] attributes-contents fx-dialog-window ;
: attribute-keys ( key -- )
  case
    9          of focus at-name = if at-value else at-name then to focus endof
    key-up     of at-selected 1- at-select endof
    key-down   of at-selected 1+ at-select endof
    key-switch of next-window endof
    drop exit
  endcase  0 to ui-key ;
: open-attributes ( -- )
  chosen-file at-file place-text  read-attributes  0 at-top !
  ['] draw-attributes-dialog ['] attribute-keys open-fx-dialog  new-attribute ;
