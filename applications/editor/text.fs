\ The text of the editor, with the cursor and the selection.

clip-size constant ed-size               \ so that all of it can be copied
22 constant ed-rows
64 constant ed-columns

ed-size buffer: ed-text
create ed-name max-path 1+ allot  0 ed-name c!
create ed-status 65 allot  0 ed-status c!   \ a message, until the next change

0 value ed-length
0 value ed-cursor                        \ as an offset in the text
-1 value ed-mark                         \ where the selection began, or -1
0 value ed-goal                          \ column to keep when moving up and down
variable ed-top                          \ first visible line
0 value ed-left                          \ first visible column

ed-rows line-height * constant ed-height
40 constant text-y                       \ the text is below the menu bar
180 190 ed-columns text-width 56 +  text-y ed-height + 72 +  window: editor-frame   \ also FOCUS for the text
0 0 0 0 window: dialog-place             \ for a dialog, of which there is one at a time
60 constant find-size
find-size field: find-field
find-size field: replace-field
find-size field: line-field
: text-focus? ( -- flag ) focus editor-frame = ;

: say ( text length -- )
  64 min ed-status place-text ;
: say-error ( -- ) last-error say ;

\ Positions in the text

: ed-at      ( position -- address ) ed-text + ;
: line-start ( position -- position )
  begin dup 0> if dup 1- ed-at c@ 10 <> else false then while 1- repeat ;
: line-end   ( position -- position )
  dup ed-at ed-length 2 pick - 10 scan drop nip ed-text - ;
: next-line  ( position -- position ) line-end 1+ ed-length min ;
: line-at    ( line -- position ) 0 swap 0 ?do next-line loop ;

: ed-lines      ( -- n ) ed-text ed-length 10 count-char 1+ ;
: cursor-line   ( -- n ) ed-text ed-cursor 10 count-char ;
: cursor-column ( -- n ) ed-cursor dup line-start - ;
: cursor-to     ( line column -- ) \ or to the end, if the line is shorter
  swap line-at tuck line-end >r + r> min to ed-cursor ;
: set-goal      ( -- ) cursor-column to ed-goal ;

: scroll-text ( lines -- )
  ed-top @ + ed-lines ed-rows - min 0 max ed-top ! ;
: show-cursor ( -- ) \ scrolls to it
  cursor-line ed-top @ min  cursor-line ed-rows - 1+ max  ed-top !
  cursor-column ed-left min  cursor-column ed-columns - 1+ max  to ed-left ;

\ The selection is what lies between the mark and the cursor, in either order.

: selection   ( -- start end )
  ed-mark 0< if ed-cursor else ed-mark then ed-cursor
  2dup min -rot max ;
: selected?   ( -- flag ) selection <> ;
: select-none ( -- ) -1 to ed-mark ;
