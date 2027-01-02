\ The window of the Task Manager: a bar for each processor, the list of processes, and a button that ends the chosen one.

default-words system-words internals file-words internals driver-words internals ui-words internals gui-words internals
task-manager-words internals

160 100 900 500 window: tasks-frame
1000 constant update-ms
0 value next-update
0 value chosen-number                    \ of the process whose row is chosen, or 0
create tasks-list list-state allot  0 tasks-list list-top !  -1 tasks-list list-chosen !

: choose-row ( -- ) \ The row of the chosen process can be another one after an update.
  -1 tasks-list list-chosen !  chosen-number 0= if exit then
  row-count 0 ?do i nth-sorted row-number @ chosen-number = if i tasks-list list-chosen ! then loop ;
: note-chosen ( -- ) tasks-list list-chosen @ dup 0< if drop 0 else nth-sorted row-number @ then to chosen-number ;
\ The first shares are there soon, and not only after a whole period.
: update-if-due ( -- )
  uptime next-update < 0= if
    update-rows choose-row  uptime usage-past if update-ms else 300 then + to next-update
  then next-update uptime - 1 max frame-in ;

\ ---- The processors, in as many columns as fit

168 constant bar-wide  24 constant bar-high
: bars-per-row ( -- n ) tasks-frame window-width @ 24 - bar-wide / 1 max ;
: bars-height ( -- n ) usage usage-processors @ bars-per-row 1- + bars-per-row / bar-high * ;
: draw-processor { n | x y -- }
  n bars-per-row mod bar-wide * 14 + to x  n bars-per-row / bar-high * 10 + to y
  s" " row-text place-text  n n>text 3 add-right  row-text count x 16 - y label
  n processor-share 1000 x 40 + y bar-wide 56 - progress ;
: draw-processors ( -- ) usage usage-processors @ 0 ?do i draw-processor loop ;

\ ---- The list. The numbers have fixed columns, and the name has the rest.

5 constant processor-columns  8 constant share-columns  11 constant time-columns  11 constant memory-columns
: name-columns ( -- n )
  tasks-frame window-width @ 56 - char-size /  processor-columns - share-columns - time-columns - memory-columns -  8 max 200 min ;
: row-line { n | row -- text length }
  n nth-sorted to row  s" " row-text place-text
  row row-name count name-columns add-left
  row row-processor @ processor-text processor-columns add-right
  row row-share @ share-text share-columns add-right
  row row-cycles @ time-text time-columns add-right
  row row-pages @ memory-text memory-columns add-right  row-text count ;
\ A click on the title of a column sorts the list by it.
: column-title { text length order x y | wide -- }
  length text-width to wide
  x y wide line-height place
  clicked? if order to row-order  sort-rows choose-row then
  text length  row-order order = if accent-colour else text-colour then  rx ry draw-text ;
: title-at-end { text length order column y -- } \ ends where the column does
  text length order  column length - char-size * 18 +  y column-title ;
: draw-titles { y | column -- }
  s" Name" by-name 18 y column-title
  name-columns processor-columns + to column  s" CPU" by-processor column y title-at-end
  share-columns +to column  s" Share" by-share column y title-at-end
  time-columns +to column  s" Time" by-time column y title-at-end
  memory-columns +to column  s" Memory" by-memory column y title-at-end ;

\ ---- Ending a process

: chosen-row ( -- row | 0 ) tasks-list list-chosen @ dup 0< if drop 0 else nth-sorted then ;
: can-end? ( -- flag ) \ The kernel checks that again.
  chosen-row dup if row-kind @ dup window-kind = over job-kind = or swap command-kind = or then ;
create tasks-message 80 allot
: end-chosen ( -- )
  0 tasks-message c!  can-end? 0= if exit then
  chosen-number ['] end-numbered catch if drop s" This process cannot be ended alone." tasks-message place-text then
  uptime 200 + to next-update ;

\ ---- The window

: memory-line ( -- text length )
  tasks-message c@ if tasks-message count exit then
  s" Free memory: " row-text place-text  usage usage-free @ 256 / n>text add-text  s"  MiB" add-text  row-text count ;
: list-rows ( y -- n ) \ that fit between there and the line at the bottom
  tasks-frame window-height @ title-height - swap - 52 - line-height / 3 max ;
: tasks-key { rows -- } \ UI-KEY
  ui-key row-count tasks-list move-chosen if note-chosen  tasks-list rows show-chosen  0 to ui-key exit then
  ui-key key-delete = if end-chosen 0 to ui-key then ;
: draw-tasks { | y rows -- }
  720 340 tasks-frame resizable  update-if-due
  s" Task Manager" tasks-frame window
  mouse-pressed press-window tasks-frame = and if tasks-frame to focus then
  draw-processors  bars-height 20 + to y  y draw-titles
  y 28 + to y  y list-rows to rows
  focus tasks-frame = if rows tasks-key then
  row-count rows 18 y  tasks-frame window-width @ 32 -  ['] row-line tasks-list list-box
  if note-chosen 0 tasks-message c! then
  tasks-frame window-height @ title-height - 38 - to y
  memory-line 14 y 6 + label
  can-end? if s" End process" tasks-frame window-width @ 214 - y 200 28 button if end-chosen then then ;
: show-tasks ( -- ) ['] draw-tasks draw-with  tasks-frame to focus ;

export show-tasks
