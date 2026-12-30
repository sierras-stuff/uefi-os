\ A text editor. Each file that is open has a window and a process of its own, with its own
\ copy of the variables here. So most words of the editor only know about one text.
\
\ This file has the text, with the cursor and the selection. The other files of this
\ folder add changes to it, files, the window and the commands.

default-words file-words internals ui-words internals gui-words internals
part editor-words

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

\ These are different in each process, because the kernel compares them: the window, which is
\ also what FOCUS is while its text gets the keys, and those of the dialogs, with their fields.
0 value editor-frame
0 value dialog-place                     \ the window of a dialog, of which there is one at a time
0 value find-field
0 value replace-field
0 value line-field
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
