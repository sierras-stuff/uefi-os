\ Spots for a window that shows rows of text and knows all of them. A spot consists of the number of a row and a column. When the rows are made
\ again, the window selects nothing, or finds the new spots itself.

65536 constant row-spots                 \ more than a row has characters
: row-spot ( row column -- spot ) swap row-spots * + ;
: spot-row ( spot -- row ) row-spots / ;
: spot-column ( spot -- column ) row-spots mod ;

\ What the window says about its rows
0 value rows-shown                       \ -- top visible count
0 value text-of-row                      \ row -- text length
0 value first-column                     \ row -- column, where its text begins in the window
0 value after-row                        \ row -- char | 0, which comes before the next row in what is copied
: row-length-of ( row -- n ) text-of-row execute nip ;
: last-spot ( -- spot ) rows-shown execute nip nip 1- 0 max  dup row-length-of row-spot ;

: mouse-row-spot { | row count -- spot } \ in the rectangle of the text
  rows-shown execute to count
  ( top visible ) 1-  mouse-y ry - 0 max line-height /  min + to row
  count 0= if 0 exit then
  row count < 0= if last-spot exit then
  row  mouse-x rx - char-size /  row first-column execute -  0 max  row row-length-of min  row-spot ;
: selects-rows ( rows-shown text-of-row first-column after-row scroll-word -- )
  ['] mouse-row-spot swap selects-with
  to after-row  to first-column  to text-of-row  to rows-shown  select-nothing ;

: selected-columns { row | start end length -- first last } \ the same twice if nothing of this row is selected
  selected? 0= if 0 0 exit then
  selection to end to start  row row-length-of to length
  start row row-spots * - 0 max length min  end row row-spots * - 0 max length min ;
: draw-selected { row x y | first last -- } \ behind the text, whose first character is at X
  row selected-columns to last to first
  first last < if selection-colour  first text-width x +  y  last first - text-width line-height box then ;

: copy-row { row | first last -- }
  row selected-columns to last to first
  row text-of-row execute drop first +  last first -  add-copied
  row selection nip spot-row < if row after-row execute ?dup if add-copied-char then then ;
: copy-rows ( -- )
  selected? 0= if exit then  copy-nothing
  selection spot-row 1+ swap spot-row ?do i copy-row loop  clip-copied ;
: select-all-rows ( -- ) 0 to select-from  last-spot to select-to ;
