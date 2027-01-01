\ Text fields in a window. Their contents are described in common/ui/fields.fs.

\ Whether a key was typed that is for this field. Esc is left for RUN-UI.
: key-for? ( field -- flag ) focus =  ui-key 0<> and  ui-key key-escape <> and ;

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

export text-field
