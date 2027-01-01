\ The output in the Forth window: scrolling, selecting with the mouse, and copying

20 value visible-lines
: lines-height ( -- n ) visible-lines line-height * ;
variable scrolled                        \ lines scrolled back from the newest
variable lines-above                     \ the same, as the scroll bar counts
: max-scroll ( -- n ) transcript-lines visible-lines - 0 max ;
: scroll-back ( n -- ) scrolled @ + 0 max max-scroll min scrolled ! ;
: draw-scrollbar ( -- )
  max-scroll scrolled @ - lines-above !
  lines-above transcript-lines visible-lines
  transcript-width text-width 24 + 12 lines-height scrollbar
  max-scroll lines-above @ - scrolled ! ;

\ ---- What is selected lies between two spots. A spot is a place between two characters: the number of the line and a column,
\ as one number. Lines keep their numbers when others come after them, so the selection stays with its text.

128 constant line-spots                  \ more than there are columns
: spot ( line column -- spot ) swap line-spots * + ;
: spot-line ( spot -- line ) line-spots / ;
: spot-column ( spot -- column ) line-spots mod ;
-1 value select-from                     \ where the mouse button went down, or -1
0 value select-to
: selection ( -- start end ) select-from select-to 2dup min -rot max ;
: selected? ( -- flag ) select-from 0< 0=  select-from select-to <>  and ;
: select-nothing ( -- ) -1 to select-from ;

0 value newest                           \ the number of the newest line, in this frame
: oldest-spot ( -- spot ) transcript-newest transcript-lines - 1+ 0 spot ;
: row-line ( row -- line ) newest scrolled @ - visible-lines 1- - + ;
\ The columns of a line that are selected. The end of the line counts as one more, if the next line is selected, too.
: selected-part { line length | start end -- first last }
  selection to end to start
  start spot-line line > end spot-line line < or if 0 0 exit then
  start spot-line line = if start spot-column length min else 0 then
  end spot-line line = if end spot-column length min else length 1+ then ;

: mouse-spot { | row -- spot } \ in the rectangle of the output, or the nearest one
  mouse-y ry - 0 max line-height /  visible-lines 1- min  to row
  row row-line  mouse-x rx - 0 max char-size / transcript-width min  spot  oldest-spot max ;
\ Above and below the output, dragging scrolls, and the faster the further away the mouse is.
: scroll-along ( -- )
  mouse-y ry < if ry mouse-y - line-height / 1+ scroll-back then
  mouse-y ry rh + >= if ry rh + mouse-y - line-height / 1- scroll-back then ;
: select-output ( -- )
  8 12 transcript-width 1+ text-width lines-height place
  mouse-pressed hover? and if
    command to focus  mouse-spot dup to select-from to select-to exit
  then
  held? select-from 0< 0= and if scroll-along  mouse-spot to select-to then ;

\ ---- Drawing it

: draw-selected { row length | first last -- }
  selected? 0= if exit then
  row row-line length selected-part to last to first
  first last < if
    selection-colour  first text-width origin-x + 16 +  row line-height * origin-y + 10 +
    last first - text-width line-height box
  then ;
\ The kernel sends as many lines at once as fit in a message.
25 constant lines-at-once
: output-part ( row -- text length ) \ from this row on
  visible-lines over - lines-at-once min  { row count }
  scrolled @ visible-lines + row - count -  count transcript-part ;
: draw-output { | text length size -- }
  select-from 0< 0= mouse-pressed or if transcript-newest to newest then
  select-output
  selected? if selection nip oldest-spot < if select-nothing then then    \ These lines are gone.
  visible-lines 0 do
    i lines-at-once mod 0= if i output-part to length to text then
    text length 10 first-of to size
    i size draw-selected
    text size 16 i line-height * 12 + label
    size 1+ length min to size  size +to text  size negate +to length
  loop ;

\ ---- Copying. While something is selected, Ctrl-C is a key.

0 value copying                          \ what COPIES-AT has been told
: tell-copies ( -- )
  selected? if command else 0 then  dup copying = if drop exit then  dup to copying copies-at ;

memory: copied  0 value copied-length
: add-copied { text length -- }
  copied-length length + copied need-memory copied-length +  text swap length move
  length +to copied-length ;
create line-end 10 c,
\ Another task can print at any time, and then a line has another age. So this asks again until nothing has come in between.
: numbered-line { line | number text length continues? -- text length continues? }
  begin
    transcript-newest to number
    number line - transcript-continues? to continues?
    number line - transcript to length to text
  transcript-newest number = until  text length continues? ;
: copy-line { line more? | text length continues? first last -- } \ with the end of the line, if there is more
  line numbered-line to continues? to length to text
  line length selected-part to last to first
  text first +  last length min first - 0 max  add-copied
  more? continues? 0= and if line-end 1 add-copied then ;    \ A line that was too long is complete again.
: copy-output { | line last -- }
  selected? 0= if exit then  0 to copied-length
  selection spot-line to last  oldest-spot max spot-line to line
  begin line last > 0= while  line  line last < copy-line  1 +to line  repeat
  copied-length if copied memory-at @ copied-length clip! then ;
