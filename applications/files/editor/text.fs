\ The text of the editor, with the cursor and the selection.

22 value ed-rows                         \ how much of the text is visible
64 value ed-columns
4 value ed-margin                        \ characters for the numbers of the lines, and a gap

memory: ed-memory
: ed-text ( -- address ) ed-memory memory-at @ ;

0 value ed-length
0 value ed-cursor                        \ as an offset in the text
-1 value ed-mark                         \ where the selection began, or -1
0 value ed-goal                          \ column of a row to keep when moving up and down
variable ed-top                          \ first visible row

: ed-height ( -- n ) ed-rows line-height * ;
40 constant text-y                       \ the text is below the menu bar
120 190 ed-columns ed-margin + text-width 56 +  text-y ed-height + 72 +  window: editor-frame   \ also FOCUS for the text
0 0 0 0 window: dialog-place             \ for a dialog, of which there is one at a time
60 constant find-size
find-size field: find-field
find-size field: replace-field
find-size field: line-field
: text-focus? ( -- flag ) focus editor-frame = ;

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

\ ---- The rows of the window. A line that does not fit in the width takes several.

structure
  cell: row-start                        \ position of the first character
  cell: row-line                         \ number of the line that the row belongs to, from 0
end-structure row-size
memory: rows
0 value row-count
0 value rows-for                         \ the width that the rows were made for, or 0 if the text has changed
: nth-row ( n -- row ) row-size * rows memory-at @ + ;
: add-row { start line | row -- }
  row-count 1+ row-size * rows need-memory drop  row-count nth-row to row  1 +to row-count
  start row row-start !  line row row-line ! ;

\ How much of a line fits in a row: up to the last blank, which may be just outside of the window, as nobody sees it there.
\ A word that is longer than a row is divided, and a row never consists only of the blanks before such a word.
: row-fits { start end | text first at -- position }
  end start - ed-columns > 0= if end exit then
  start ed-at to text  0 to first  ed-columns to at
  begin first ed-columns < if text first + c@ bl = else false then while 1 +to first repeat
  begin at first > if text at + c@ bl <> else false then while -1 +to at repeat
  at first > if at 1+ else ed-columns then  start + ;
: make-rows { | start end line next -- }
  0 to row-count
  begin
    start line-end to end
    begin start line add-row  start end row-fits to next  next end < while next to start repeat
    end ed-length <
  while end 1+ to start  1 +to line repeat
  ed-columns to rows-for ;
: text-rows ( -- n ) rows-for ed-columns <> if make-rows then row-count ;
: row-at ( position -- n ) \ the last row that does not begin after it
  text-rows { position above | below middle -- n }
  begin above below - 1 > while
    below above + 2/ to middle
    middle nth-row row-start @ position > if middle to above else middle to below then
  repeat below ;
: line-begins? ( n -- flag ) dup if dup 1- nth-row row-line @ swap nth-row row-line @ <> else drop true then ;
: line-ends? ( n -- flag ) 1+ dup row-count < if line-begins? else drop true then ;
: row-end ( n -- position ) \ the last place for the cursor in this row
  dup line-ends? if nth-row row-start @ line-end else 1+ nth-row row-start @ 1- then ;
: cursor-row ( -- n ) ed-cursor row-at ;
: row-column ( -- n ) ed-cursor cursor-row nth-row row-start @ - ;
: to-row ( n column -- ) \ or to the end, if the row is shorter
  swap { n } n nth-row row-start @ + n row-end min to ed-cursor ;
: set-goal ( -- ) row-column to ed-goal ;

: scroll-text ( rows -- )
  ed-top @ + text-rows ed-rows - min 0 max ed-top ! ;
: show-cursor ( -- ) \ scrolls to it
  cursor-row ed-top @ min  cursor-row ed-rows - 1+ max  ed-top ! ;

\ The selection is what lies between the mark and the cursor, in either order.

: selection   ( -- start end )
  ed-mark 0< if ed-cursor else ed-mark then ed-cursor
  2dup min -rot max ;
: selected?   ( -- flag ) selection <> ;
: select-none ( -- ) -1 to ed-mark ;
