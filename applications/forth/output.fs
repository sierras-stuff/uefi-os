\ The output in the Forth window: breaking it into rows, scrolling, selecting with the mouse, and copying

64 value output-columns                  \ how many characters fit next to each other
20 value visible-lines
: lines-height ( -- n ) visible-lines line-height * ;

\ ---- The kernel keeps the output in pieces of up to TRANSCRIPT-WIDTH characters, as a longer line continues in the next
\ piece. Each has a number that no other one gets. Here is a copy of them, so that only new ones have to be asked for.

512 constant kept-pieces                 \ as many as in the kernel, see transcript.h
structure
  cell: piece-length
  cell: piece-continues?
  transcript-width bytes: piece-text
end-structure piece-size
memory: pieces
0 value first-piece  -1 value last-piece \ their numbers
: piece ( number -- address ) kept-pieces mod piece-size * pieces memory-at @ + ;

\ The kernel sends a line end after each piece that does not continue. One that does is always full.
: take-pieces { text length number | size ends? -- }
  begin length while
    text length transcript-width min 10 first-of to size
    size length < if text size + c@ 10 = else false then to ends?
    text number piece piece-text size move
    size number piece piece-length !  ends? 0= number piece piece-continues? !
    size ends? 1 and + to size  size +to text  size negate +to length  1 +to number
  repeat ;
25 constant pieces-at-once               \ These fit in a message.
\ The last piece may have changed since the last frame, so it is always asked for.
: update-pieces { | newest oldest number count length -- changed? } \ whether the rows have to be made again
  kept-pieces piece-size * pieces need-memory drop
  transcript-range to newest to oldest
  last-piece first-piece < 0= if last-piece piece piece-length @ else -1 then to length
  last-piece oldest max to number
  begin number newest > 0= while
    newest number - 1+ pieces-at-once min to count
    number count transcript-part number take-pieces  count +to number
  repeat
  newest last-piece <> oldest first-piece <> or
  newest to last-piece  oldest to first-piece
  last-piece piece piece-length @ length <> or ;

\ ---- A spot is a place between two characters of the output: the number of the piece and a column in it, as one number.
\ Pieces keep their numbers when others come after them, so a spot stays with its text, whatever the width of the window is.

128 constant piece-spots                 \ more than a piece has characters
: spot ( number column -- spot ) swap piece-spots * + ;
: spot-piece ( spot -- number ) piece-spots / ;
: spot-column ( spot -- column ) piece-spots mod ;
\ Both are for spots in the same line, where all pieces but the last one are full.
: distance { from behind -- n }
  behind spot-piece from spot-piece - transcript-width *  behind spot-column + from spot-column - ;
: spot-after { from n -- spot } \ At the end of a piece, it is that end and not the beginning of the next one.
  from spot-column n + to n
  n if from spot-piece n 1- transcript-width / +  n 1- transcript-width mod 1+ else from spot-piece 0 then spot ;

\ ---- The rows of the window. A line that does not fit in the width takes several.

structure
  cell: row-spot                         \ where it begins
  cell: row-length
  cell: row-ends?                        \ whether the line ends with it
end-structure row-size
memory: rows
0 value row-count
: nth-row ( n -- address ) row-size * rows memory-at @ + ;
: add-row { from length ends? | row -- }
  row-count 1+ row-size * rows need-memory drop  row-count nth-row to row  1 +to row-count
  from row row-spot !  length row row-length !  ends? row row-ends? ! ;
0 value line-piece                       \ the first piece of a line
: line-char ( n -- char ) \ of that line
  transcript-width /mod line-piece + piece piece-text + c@ ;
\ How much of a line fits in a row: up to the last blank, which may be just outside of the window, as nobody sees it there.
\ A word that is longer than a row is divided, and a row never consists only of the blanks before such a word.
: row-fits { at length | first last -- n }
  length at - output-columns > 0= if length at - exit then
  at to first  at output-columns + to last
  begin first at - output-columns < if first line-char bl = else false then while 1 +to first repeat
  begin last first > if last line-char bl <> else false then while -1 +to last repeat
  last first > if last at - 1+ else output-columns then ;
: break-line { number length | at size -- } \ of the line that begins with this piece
  number to line-piece
  begin
    at length row-fits to size
    number at transcript-width / +  at transcript-width mod  spot  size  at size + length =  add-row
    size +to at
  at length = until ;
: make-rows { | number start length -- }
  0 to row-count  first-piece to number
  begin number last-piece > 0= while
    number to start  0 to length
    begin
      number piece piece-length @ +to length
      number piece piece-continues? @  number last-piece < and  1 +to number
    while repeat
    start length break-line
  repeat ;
: row-of ( spot -- n ) \ the last one that does not begin after it
  row-count begin 1- dup 0> if 2dup nth-row row-spot @ < else false then while repeat  nip 0 max ;
\ A row can have parts of several pieces.
memory: row-buffer
: row-text { n | number column left size place -- text length }
  n nth-row row-spot @ dup spot-piece to number spot-column to column  n nth-row row-length @ to left
  left row-buffer need-memory to place
  begin left while
    transcript-width column - left min to size
    number piece piece-text column +  place  size move
    size +to place  size negate +to left  0 to column  1 +to number
  repeat
  row-buffer memory-at @  n nth-row row-length @ ;

\ ---- Scrolling. The newest row is the last one in the window.

variable scrolled                        \ rows scrolled back from the newest
variable rows-above                      \ the same, as the scroll bar counts
: max-scroll ( -- n ) row-count visible-lines - 0 max ;
: scroll-back ( n -- ) scrolled @ + 0 max max-scroll min scrolled ! ;
: shown-row ( n -- row ) row-count visible-lines - scrolled @ - + ;  \ below 0 if there are not enough to fill the window
: draw-scrollbar ( -- )
  max-scroll scrolled @ - rows-above !
  rows-above row-count visible-lines
  output-columns text-width 24 + 12 lines-height scrollbar
  max-scroll rows-above @ - scrolled ! ;

0 value broken-for                       \ the number of columns that the rows were made for
: update-output { | bottom -- } \ in each frame, before anything else
  update-pieces
  output-columns broken-for = if if make-rows then  0 scroll-back exit then  drop
  \ With another width, the same text stays at the bottom.
  scrolled @ if visible-lines 1- shown-row 0 max nth-row row-spot @ else -1 then to bottom
  make-rows  bottom 0< if 0 else row-count 1- bottom row-of - then scrolled !  0 scroll-back
  output-columns to broken-for  output-columns set-output-width ;

\ ---- What is selected lies between two spots.

-1 value select-from                     \ where the mouse button went down, or -1
0 value select-to
: selection ( -- start end ) select-from select-to 2dup min -rot max ;
: selected? ( -- flag ) select-from 0< 0=  select-from select-to <>  and ;
: select-nothing ( -- ) -1 to select-from ;
: oldest-spot ( -- spot ) first-piece 0 spot ;

\ The columns of a row that are selected. The end of a line counts as one more, if the next line is selected, too.
: selected-part { row | start end from behind length -- first last }
  selection to end to start
  row nth-row row-spot @ to from  row nth-row row-length @ to length
  row 1+ row-count < if row 1+ nth-row row-spot @ else last-piece 1+ 0 spot then to behind
  end from > start behind < and 0= if 0 0 exit then
  start from > if from start distance length min else 0 then
  end behind < if from end distance length min else length row nth-row row-ends? @ 1 and + then ;

: mouse-spot { | row -- spot } \ in the rectangle of the output, or the nearest one
  mouse-y ry - 0 max line-height /  visible-lines 1- min shown-row to row
  row 0< if oldest-spot exit then
  row nth-row row-spot @  mouse-x rx - 0 max char-size /  row nth-row row-length @ min  spot-after ;
\ Above and below the output, dragging scrolls, and the faster the further away the mouse is.
: scroll-along ( -- )
  mouse-y ry < if ry mouse-y - line-height / 1+ scroll-back then
  mouse-y ry rh + >= if ry rh + mouse-y - line-height / 1- scroll-back then ;
: select-output ( -- )
  8 12 output-columns 1+ text-width lines-height place
  mouse-pressed hover? and if
    command to focus  mouse-spot dup to select-from to select-to exit
  then
  held? select-from 0< 0= and if scroll-along  mouse-spot to select-to then ;

\ ---- Drawing it

: draw-selected { n row | first last -- }
  selected? 0= if exit then
  row selected-part to last to first
  first last < if
    selection-colour  first text-width origin-x + 16 +  n line-height * origin-y + 10 +
    last first - text-width line-height box
  then ;
: draw-output { | row -- }
  select-output
  selected? if selection nip oldest-spot < if select-nothing then then    \ These lines are gone.
  visible-lines 0 do
    i shown-row to row
    row 0< 0= if  i row draw-selected  row row-text 16 i line-height * 12 + label  then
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
: copy-piece { number | start end first last -- } \ A line is copied as it was printed, whatever its rows are.
  selection to end to start
  start spot-piece number = if start spot-column else 0 then to first
  end spot-piece number = if end spot-column else transcript-width then  number piece piece-length @ min to last
  number piece piece-text first +  last first - 0 max  add-copied
  number end spot-piece <  number piece piece-continues? @ 0= and if line-end 1 add-copied then ;
: copy-output ( -- )
  selected? 0= if exit then  0 to copied-length
  selection { start end }
  end spot-piece last-piece min 1+  start spot-piece first-piece max  ?do i copy-piece loop
  copied-length if copied memory-at @ copied-length clip! then ;
