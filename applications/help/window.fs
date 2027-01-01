\ The window: a field for what to look for, and below it a list of entries or one entry. Without a text in the
\ field, the list has the subjects.

64 constant max-search
max-search field: search-field           \ has the focus, as all keys work from there
create found-for max-search 1+ allot     \ the text in the field when the list was made
-1 value shown-entry                     \ the word or subject that the window shows, or -1 for what was found
0 value chosen                           \ the row that Enter opens
variable top-row                         \ the first row that is visible
24 value visible-rows

80 constant help-y                       \ below the field
100 80 help-columns text-width 56 + 700 window: help-frame

: shows-list? ( -- flag ) shown-entry dup 0< swap subject? or ;
: help-rows ( -- n ) shows-list? if listed-count else row-count then ;
: scroll-to ( n -- ) help-rows visible-rows - min 0 max top-row ! ;
: choose ( n -- ) \ the nearest that there is, and scrolls to it
  listed-count 1- min 0 max to chosen
  top-row @ chosen min  chosen visible-rows - 1+ max  top-row ! ;

\ ---- What is shown

: fill-rows ( -- )
  shown-entry 0< if
    found-for count -trailing dup if list-matches else 2drop list-subjects then exit
  then
  shown-entry subject? if shown-entry list-subject else shown-entry nth-entry lay-out then ;

\ What the window has shown before, for going back. The text of the field belongs to it.
structure
  cell: past-entry
  cell: past-chosen
  cell: past-top
  max-search 1+ bytes: past-search
end-structure past-size
32 past-size table: nth-past
0 value past-count
: remember { | past -- }
  past-count ['] nth-past need-entry to past  1 +to past-count
  shown-entry past past-entry !  chosen past past-chosen !  top-row @ past past-top !
  found-for count past past-search place-text ;
: show-entry ( n -- ) remember  to shown-entry  0 to chosen  0 top-row !  fill-rows ;
: show-subjects ( -- )
  shown-entry 0< found-for c@ 0= and if exit then
  remember  -1 to shown-entry  0 found-for c!  search-field clear-field  0 to chosen  0 top-row !  fill-rows ;
: go-back { | past -- }
  past-count 0= if exit then
  -1 +to past-count  past-count nth-past to past
  past past-entry @ to shown-entry  past past-search count found-for place-text
  found-for count search-field set-field
  fill-rows  past past-chosen @ to chosen  past past-top @ scroll-to ;
: open-chosen ( -- ) shows-list? listed-count 0<> and if chosen nth-listed show-entry then ;

\ Each change of the field makes a new list. Only the first one after an entry can be undone with GO-BACK.
: search ( -- )
  search-field field-text found-for count text= if exit then
  shown-entry 0< 0= found-for c@ 0= or if remember then
  search-field field-text found-for place-text
  -1 to shown-entry  0 to chosen  0 top-row !  fill-rows ;

\ ---- Keys. Those that the window does not use are for the field.

: move-by ( n -- ) shows-list? if chosen + choose else top-row @ + scroll-to then ;
: help-key ( key -- used? )
  true swap case
    key-up        of -1 move-by endof
    key-down      of 1 move-by endof
    key-page-up   of 2 visible-rows - move-by endof
    key-page-down of visible-rows 2 - move-by endof
    key-enter     of open-chosen endof
    key-escape    of go-back endof
    key-switch    of next-window endof
    nip false swap
  endcase ;
: send-key ( -- )
  focus search-field =  ui-key 0<> and if ui-key help-key if 0 to ui-key then then ;

\ ---- The mouse

: row-here ( -- n | -1 ) \ under the mouse
  hover? 0= if -1 exit then
  mouse-y ry - line-height / top-row @ +  dup help-rows < 0= if drop -1 then ;
: link-at { row column -- entry | -1 } \ The name of the shown word itself leads nowhere.
  row nth-row row-text @ row nth-row row-length @ column word-around named-entry
  dup shown-entry = if drop -1 then ;
: link-here { | row -- entry | -1 }
  row-here to row  row 0< if -1 exit then
  row  mouse-x rx - char-size /  link-at ;
: use-mouse { | target -- }
  mouse-pressed hover? and if search-field to focus then
  clicked? 0= if exit then
  shows-list? if row-here to target  target 0< 0= if target to chosen open-chosen then exit then
  link-here to target  target 0< 0= if target show-entry then ;

\ ---- Drawing

$f0f0ea constant example-colour
: row-place ( row -- x y ) rx swap top-row @ - line-height * ry + ;    \ of a visible one
: draw-listed { row | entry text length -- }
  row nth-listed to entry
  row chosen = if selection-colour row row-place help-columns text-width line-height box then
  entry nth-name accent-colour row row-place 2 + draw-text
  entry nth-entry summary to length to text
  text length text-colour  row row-place 2 + swap entry nth-entry summary-column text-width + swap draw-text ;
: draw-row { row | place -- }
  row nth-row to place
  place row-example? @ if example-colour row row-place help-columns text-width line-height box then
  place row-text @ place row-length @
  row if text-colour else accent-colour then  row row-place 2 + draw-text ;
: underline-link { | row column start length -- } \ the word under the mouse, if a click opens its entry
  link-here 0< if exit then
  row-here to row  mouse-x rx - char-size / to column
  row nth-row row-text @ row nth-row row-length @ column word-around to length to start
  accent-colour
  row row-place 18 + swap  start row nth-row row-text @ - text-width + swap
  length text-width 1 box ;
: draw-help ( -- )
  16 help-y help-columns text-width visible-rows line-height * place
  use-mouse
  rect  true pane  rect!
  visible-rows 0 do
    i top-row @ + dup help-rows < if shows-list? if draw-listed else draw-row then else drop then
  loop
  shows-list? 0= if underline-link then ;

create help-line 100 allot
: amount ( n text length -- ) { n text length }
  n n>text help-line place-text  text length help-line append-text
  n 1 <> if [char] s help-line append-char then ;
: say-state ( -- text length ) \ below the list
  shown-entry 0< 0= if
    shows-list? if listed-count s"  word" amount  help-line count else s" A click on a word opens its entry." then exit
  then
  found-for c@ 0= if entry-count word-count - 1- s"  subject" amount  s" . Typing searches all entries." help-line append-text  help-line count exit then
  listed-count 0= if s" Nothing mentions that." exit then
  listed-count s"  word" amount  help-line count ;
create title-line 64 allot
: help-title ( -- text length )
  shown-entry 0< if s" Help" exit then
  s" Help: " title-line place-text  shown-entry nth-name 40 min title-line append-text  title-line count ;

\ ---- The menus and the window

: close-help ( -- ) true to closed ;
: press-help ( key -- ) help-key drop ;
items: help-file-items
  ' close-help    runs: Close
items: help-go-items
  key-escape      presses: Back|Esc
  ' show-subjects runs: Subjects
  key-switch      presses: Next window|Ctrl-W
: draw-help-menus ( -- )
  help-frame window-width @ menu-bar
  s" File" menu if help-file-items ['] press-help menu-items then
  s" Go" menu if help-go-items ['] press-help menu-items then ;

: draw-help-window ( -- )
  help-title help-frame window
  open-bar current-window = 0= if send-key then    \ Otherwise, Esc closes the menu.
  s" Back" 10 36 90 32 button if go-back then
  search-field 110 36 help-columns text-width 72 - text-field drop  search
  wheel-here 3 * ?dup if top-row @ + scroll-to then
  top-row help-rows visible-rows help-columns text-width 28 + help-y visible-rows line-height * scrollbar
  draw-help
  say-state 12 help-y visible-rows line-height * + 14 + label
  draw-help-menus ;

: fit-rows ( -- ) \ The window gets as high as there is room for.
  screen-height 280 - line-height / 30 min 8 max to visible-rows
  help-y visible-rows line-height * + 44 + title-height + help-frame window-height ! ;
: begin-help ( -- )
  help-text read-entries  fit-rows
  search-field clear-field  0 found-for c!  -1 to shown-entry  0 to past-count  0 to chosen  0 top-row !  fill-rows ;
: show-help ( -- ) begin-help  ['] draw-help-window draw-with  search-field to focus ;
: open-help { name size -- } \ the entry of a word, or else what mentions it
  name size entry-of dup 0< if
    drop  name size search-field set-field search
  else dup shown-entry = if drop else show-entry then then
  search-field to focus ;

export show-help open-help
