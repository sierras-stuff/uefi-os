\ Tables. The page is read twice up to the end of the table: first to find out how wide each column would like to be, and then to make the
\ lines. The cells of a row become lines one below the other, each as wide as its column, and these are then put together into lines of
\ the page. Tables with images or other tables in them only arrange a page, so their cells are shown as they come.

0 enum: no-table measuring placing
no-table value table-state
: measuring? ( -- flag ) table-state measuring = ;
0 value piece-word                       \ reads the next piece of the page (page.fs)

structure
  cell: column-most                      \ the longest line
  cell: column-least                     \ the longest word
  cell: column-width
end-structure column-size
8 column-size table: table-column
0 value column-count
structure
  cell: cell-first                       \ its first line
  cell: cell-lines
  cell: cell-place                       \ where it begins in the row
end-structure cell-size
8 cell-size table: row-cell
0 value cell-count
2 constant between-columns

0 value row-first  0 value row-out       \ the lines and the characters before this row
0 value cell-column                      \ the first column of the cell, or of the next one
0 value cell-span                        \ and how many it has
false value in-cell
0 value table-indent
10000 constant no-limit                  \ characters in a line, while the columns are measured

: row-or-line ( -- line ) table-state if row-first else line-count then ;
: need-column ( n -- )
  begin dup column-count < 0= while
    column-count ['] table-column need-entry column-size erase  1 +to column-count
  repeat drop ;
: span-width { first count | width -- width }
  count 0 ?do first i + table-column column-width @ +to width loop  width count 1- between-columns * + ;
: drop-row ( -- ) row-first to line-count  row-out to out  row-out to line-begin  false to gap ;

: longest-word { line | longest size -- n }
  line line-length w@ 0 ?do
    line line-start l@ i + web-text + c@ bl = if 0 to size else 1 +to size  size longest max to longest then
  loop longest ;
: least-most { most least n | column -- } \ for column N
  n table-column to column  most column column-most @ max column column-most !  least column column-least @ max column column-least ! ;
: measure-cell { | most least line -- }
  line-count row-first ?do
    i web-line to line
    line line-indent w@ line line-length w@ + most max to most
    line line-indent w@ line longest-word + least max to least
  loop
  \ If the cell has several columns, the last one gets what the others leave.
  cell-span 1- 0 ?do cell-column i + table-column column-most @ between-columns +  dup negate +to most  negate +to least loop
  most least cell-column cell-span + 1- least-most  drop-row ;
: empty-end? ( first -- flag ) line-count over > if drop line-count 1- web-line line-length w@ 0= else drop false then ;
: end-cell { | entry -- }
  in-cell 0= if exit then  false to in-cell
  new-line  0 to mark  0 to indent  0 to hang  list-floor to list-depth  false to as-written  0 to look
  measuring? if measure-cell else
    cell-count ['] row-cell need-entry to entry  1 +to cell-count
    begin first-line empty-end? while -1 +to line-count repeat
    first-line entry cell-first !  line-count first-line - entry cell-lines !
    cell-column if 0 cell-column span-width between-columns + else 0 then entry cell-place !
  then  cell-span +to cell-column ;
: start-cell ( -- )
  end-cell  line-begin to out  false to gap  -1 to star-end  true to in-cell
  s" colspan" number-of 1 max 100 min to cell-span
  cell-column cell-span + 1- need-column
  line-count to first-line
  measuring? if no-limit else cell-column cell-span span-width 1 max then to columns
  tag-name count s" th" text= if mark-quiet to mark then ;

\ ---- One row

: add-character ( char mark -- ) \ without a limit for the line
  out text-room >= if more-text then
  out 4 * web-marks + l!  out web-text + c!  1 +to out ;
: fill-to ( n -- ) line-begin + begin dup out > while bl 0 add-character repeat drop ;
: add-cell { n entry | line at -- }
  n entry cell-lines @ >= if exit then
  entry cell-first @ n + web-line to line  line line-start l@ to at
  entry cell-place @ line line-indent w@ + fill-to
  line line-length w@ 0 ?do  at i + web-text + c@  at i + 4 * web-marks + l@  add-character  loop ;
: put-row { | high made -- }
  cell-count 0 ?do i row-cell cell-lines @ high max to high loop
  line-count to made  table-indent to indent  out to line-begin
  high 0 ?do
    cell-count 0 ?do j i row-cell add-cell loop
    i 1+ high = if look-rule to look then  out dup end-line-at
  loop  0 to look
  high 0 ?do made i + web-line row-first i + web-line line-size move loop
  row-first high + to line-count  0 to indent ;
: end-row ( -- )
  end-cell  measuring? if drop-row else cell-count if put-row then then
  line-count to row-first  out to row-out  out to line-begin  0 to cell-count  0 to cell-column  false to gap ;

\ ---- All of it

\ A column that needs no more than an equal part of the room gets what it needs. Then the parts of the others become larger.
: give-small { room | left column -- room count } \ what is left, and for how many columns
  column-count to left
  column-count 0 ?do i table-column 0 swap column-width ! loop
  begin
    false  column-count 0 ?do
      i table-column to column
      column column-width @ 0=  column column-most @ room left 1 max / <= and if
        column column-most @ 1 max  dup column column-width !  negate +to room  -1 +to left  drop true
      then
    loop
  0= until room left ;
: open-columns { xt | sum -- n } \ the sum for those without a width
  column-count 0 ?do i table-column column-width @ 0= if i table-column xt execute @ +to sum then loop sum ;
: set-widths { room | most least column -- } \ ROOM: for the texts of all columns
  room give-small 0= if drop exit then to room
  ['] column-most open-columns to most  ['] column-least open-columns to least
  column-count 0 ?do
    i table-column to column
    column column-width @ 0= if
      least room < if
        column column-least @  column column-most @ over -  room least - most least - 1 max */ +
      else column column-least @ room least 1 max */ then
      1 max column column-width !
    then
  loop ;
: read-rows ( -- )
  0 to cell-count  0 to cell-column  false to in-cell  line-count to row-first  out to row-out
  begin source source-end < while piece-word execute repeat  end-row ;
: table-size ( -- length ) \ up to its end tag
  s" </table" until-text ;
: simple-table? { length | size -- flag }
  source-end source - to size
  source length s" <table" part-before length =  source length s" <img" part-before length = and
  source length s" <caption" part-before length = and ;
\ The state of the page before the table is what comes back after measuring.
: read-table { | start old-end old-floor old-columns old-first old-links old-folds room -- }
  new-paragraph
  table-size dup simple-table? 0= if drop exit then
  list-floor to old-floor  list-depth to list-floor
  source to start  source-end to old-end  columns to old-columns  first-line to old-first  link-count to old-links  fold-count to old-folds
  start + to source-end  indent to table-indent  0 to indent  0 to column-count  0style
  measuring to table-state  read-rows
  old-links to link-count  old-folds to fold-count
  old-columns table-indent - column-count 1- 0 max between-columns * - to room
  room column-count 3 * < if 0 to column-count then
  start to source
  column-count if room set-widths  placing to table-state  read-rows then
  no-table to table-state  old-floor to list-floor  old-end to source-end  old-columns to columns  old-first to first-line  table-indent to indent ;

: table-tag ( -- ) closing-tag table-state or if new-paragraph else read-table then ;
' table-tag for-tags: table
: row-tag ( -- ) table-state if end-row else new-line then ;
' row-tag for-tags: tr
: cell-tag ( -- ) \ Without columns, the cells stand next to each other.
  table-state if closing-tag if end-cell else start-cell then exit then
  closing-tag 0= out line-begin > and if false to gap bl put bl put then ;
' cell-tag for-tags: td th
: rule-tag ( -- )
  measuring? if exit then  new-paragraph columns indent - 1 max 0 do [char] - put loop new-paragraph ;
' rule-tag for-tags: hr
