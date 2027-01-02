\ What a text field contains, the codes of the keys, and the clipboard, which fields share with the editor. The kernel needs them
\ for the completion of a line. The fields of windows are in user/ui/text-fields.fs.
\
\ "size field: name" creates a field. It consists of three cells, the size, the length of
\ the text and the position of the cursor, and the text.

0 value focus                            \ the field that gets what is typed
0 value field                            \ the one the words below work on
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

export field: field-text clear-field set-field key-up key-down
