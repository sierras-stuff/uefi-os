\ Text fields, and the clipboard, which they share with the editor.
\
\ "size field: name" creates a field. It consists of three cells, the size, the length of
\ the text and the position of the cursor, and the text.

0 value focus                            \ the field that gets what is typed
0 value field                            \ the one the words below work on
\ Whether a key was typed that is for this field. Esc is left for RUN-UI.
: key-for? ( field -- flag ) focus =  ui-key 0<> and  ui-key key-escape <> and ;

: field: ( size "name" -- ) create dup , 0 , 0 , allot align ;

: field-length ( -- address ) field cell+ ;
: field-cursor ( -- address ) field 2 cells + ;
: field-start  ( -- address ) field 3 cells + ;
: field-at     ( -- address ) field-start field-cursor @ + ;
: field-rest   ( -- n ) field-length @ field-cursor @ - ;

: field-text   ( field -- text length ) dup 3 cells + swap cell+ @ ;
: clear-field  ( field -- ) cell+ 0 over ! 0 swap cell+ ! ;
: set-field    ( text length field -- )
  alone to field  field @ min
  dup field-length ! dup field-cursor !  field-start swap move ;

: insert-char ( char -- )
  field-length @ field @ < if
    field-at dup 1+ field-rest move
    field-at c!  1 field-length +!  1 field-cursor +!
  else drop then ;
: delete-char ( -- ) \ the one after the cursor
  field-rest if
    field-at dup 1+ swap field-rest 1- move  -1 field-length +!
  then ;

\ The keyboard sends these codes for the editing keys.
 1 constant key-home    5 constant key-end
 2 constant key-left   28 constant key-right
16 constant key-up     14 constant key-down
20 constant key-page-up  12 constant key-page-down
 4 constant key-delete  8 constant key-backspace
10 constant key-enter   9 constant key-tab
21 constant key-clear                            \ Ctrl-U
 3 constant key-copy   24 constant key-cut      \ Ctrl-C and Ctrl-X
22 constant key-paste  26 constant key-undo     \ Ctrl-V and Ctrl-Z
25 constant key-redo                            \ Ctrl-Y
 6 constant key-find                            \ Ctrl-F
\ Added to the keys from Home to Delete if Shift is held
128 constant key-shift
: unshifted ( key -- key ) key-shift 1- and ;

\ What was copied last. It has pages of its own, so that FORGET does not have to
\ search it for addresses.
memory: clip-memory
0 value clip-length
: clipboard ( -- address ) clip-memory memory-at @ ;
: clip! ( text length -- ) dup clip-memory need-memory  over to clip-length  swap move ;
: clip-size ( -- length ) clip-length ;
: clip@ ( address size -- length ) \ copies it to there
  clip-length min tuck clipboard -rot move ;

\ As one line. The clipboard belongs to the kernel, so a process only gets a copy of what the field has room for.
memory: field-clip
: paste-in-field { | text -- }
  field @ field-clip need-memory to text
  text field @ clip@ 0 ?do
    text i + c@ dup printable? 0= if drop bl then insert-char
  loop ;

: edit-field ( key -- )
  unshifted case
    key-backspace of
      field-cursor @ if -1 field-cursor +! delete-char then endof
    key-delete of delete-char endof
    key-left   of field-cursor @ 1- 0 max field-cursor ! endof
    key-right  of field-cursor @ 1+ field-length @ min field-cursor ! endof
    key-home   of 0 field-cursor ! endof
    key-end    of field-length @ field-cursor ! endof
    key-clear  of field clear-field endof
    key-paste  of paste-in-field endof
    dup printable? if dup insert-char then
  endcase ;

: field-columns ( -- n ) rw char-size - char-size / ;
\ The first character that is visible, so that the cursor always is.
: field-scroll  ( -- n ) field-cursor @ field-columns - 1+ 0 max ;

: click-field ( -- )
  field to focus
  mouse-x rx - 8 - char-size / 0 max field-scroll +
  field-length @ min field-cursor ! ;

\ Returns true when Enter is pressed in it.
: text-field ( field x y width -- entered? )
  32 place to field
  focus 0= if field to focus then
  mouse-pressed hover? and if click-field then
  field-colour rect box  field focus = edge-of rect frame
  false
  field key-for? if
    ui-key key-enter = if drop true else ui-key edit-field then
    0 to ui-key
  then
  field-start field-scroll +
  field-length @ field-scroll - field-columns min
  text-colour rx 8 + ry 8 + draw-text
  field focus = blink? and if
    accent-colour
    field-cursor @ field-scroll - char-size * rx + 7 + ry 5 + 2 22 box
  then ;

\ A field in a dialog of an application. A field takes the focus if nothing has it, and only the one of the
\ Forth window should do that.
: dialog-field ( field x y width -- entered? )
  focus >r  r@ 0= if -1 to focus then
  text-field
  r> 0= focus -1 = and if 0 to focus then ;
