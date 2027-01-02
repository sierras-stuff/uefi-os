\ The window of the page viewer, which runs in a process, too

: web-scroll ( n -- ) web-top @ +  line-count web-rows - min 0 max web-top ! ;
: mark-at ( n -- mark ) 4 * web-marks + l@ ;
: mark-colour ( mark -- colour )
  dup mark-example and if drop text-colour exit then
  dup mark-link and if drop accent-colour exit then
  dup mark-quiet and if drop text-colour field-colour 35 mix-colours exit then
  mark-heading and if $a03020 text-colour 25 mix-colours else text-colour then ;
: web-rows-shown ( -- top visible count ) web-top @ web-rows line-count ;
: line-text ( n -- text length ) \ Images have none.
  web-line dup image-line? if drop s" " else dup line-start l@ web-text + swap line-length w@ then ;
: line-column ( n -- column ) web-line line-indent w@ ;
\ A line that had no more room goes on. If that was between two words, a blank was left out.
: after-line { n | line -- char | 0 }
  n web-line to line
  line image-line? if 0 exit then
  line line-look @ look-goes-on and 0= if 10 exit then
  n 1+ line-count < if n 1+ web-line line-start l@  line line-start l@ line line-length w@ + <> if bl exit then then 0 ;
: selects-page ( -- ) ['] web-rows-shown ['] line-text ['] line-column ['] after-line ['] web-scroll selects-rows ;
0 value marked-start  0 value marked-end \ characters of the line being drawn that are selected
: panel-colour ( -- colour ) window-colour field-colour 45 mix-colours ;
0 value link-under                       \ the one under the mouse, or 0
: link-hot? ( mark -- flag ) dup mark-example and 0<> swap mark-link and link-under = and  link-under 0<> and ;
: same-marks { start end | place first -- n } \ how many characters from START on have the same one
  start mark-at to first  start to place
  begin 1 +to place  place end < if place mark-at first = else false then while repeat
  place start - ;
: draw-marked { start length x y | first last -- } \ behind the text
  marked-start start max to first  marked-end start length + min to last
  first last < if selection-colour  first start - text-width x +  y  last first - text-width line-height box then ;
: draw-part { start length x y | marks -- }
  start mark-at to marks
  marks link-hot? if hover-colour x y length text-width line-height box else
    marks mark-code and if panel-colour x y length text-width line-height box then then
  start length x y draw-marked
  marks mark-link and 0<>  marks mark-example and 0= and if accent-colour x y 17 + length text-width 1 box then
  start web-text + length  marks mark-colour  x y draw-text
  \ The font has no bold letters, so they are drawn twice.
  marks mark-strong and if start web-text + length  marks mark-colour  x 1+ y draw-text then ;
\ The part of an image that belongs to a line. Until it is there, a frame shows its size.
: draw-strip { line y | place top high x address row -- }
  line image-of to place  line line-length w@ line-height * to top
  place place-high @ top - line-height min to high  line line-indent w@ text-width rx + to x
  place place-image @ image-state @ image-there = if
    place shown-pixels to row to address
    address if address top row * 4 * +  row  x y  place place-wide @ row min  high  draw-image then exit
  then
  edge-colour x y 1 high box  edge-colour x place place-wide @ + 1- y 1 high box
  top 0= if edge-colour x y place place-wide @ 1 box then
  top high + place place-high @ = if edge-colour x y high + 1- place place-wide @ 1 box then ;
: draw-line { n row | line x y start end length -- }
  n web-line to line
  line image-line? if line  row line-height * ry +  draw-strip exit then
  line line-indent w@ text-width rx + to x  row line-height * ry + to y
  line line-look @ look-panel and if panel-colour x 4 - y rx rw + x - 4 + line-height box then
  line line-look @ look-rule and if edge-colour x y line-height + 1- rx rw + x - 8 - 1 box then
  line line-start l@ to start  start line line-length w@ + to end
  n selected-columns start + to marked-end start + to marked-start
  begin start end < while
    start end same-marks to length  start length x y draw-part
    length +to start  length text-width +to x
  repeat ;

: link-here { | line column -- n | 0 } \ under the mouse
  mouse-y ry - line-height / web-top @ + dup line-count >= if drop 0 exit then
  web-line to line  mouse-x rx - char-size / line line-indent w@ - to column
  line image-line? if
    column text-width line image-of place-wide @ u< if line image-of place-link @ else 0 then exit
  then
  column line line-length w@ u< 0= if 0 exit then
  line line-start l@ column + mark-at mark-link and ;
: draw-page ( -- )
  16 web-bar columns text-width web-rows line-height * place
  web-frame select-with-mouse
  clicked? selected? 0= and if link-here ?dup if to chosen-link ['] open-link web-try
  then then
  hover? if link-here else 0 then to link-under
  rect  focus web-frame = pane  rect!
  web-rows 0 do i web-top @ + dup line-count < if i draw-line else drop then loop ;

19 constant key-download                 \ Ctrl-S
4 constant key-home-page                 \ Ctrl-D
12 constant key-lessons                  \ Ctrl-L
: web-key ( key -- )
  case
    key-up        of -1 web-scroll endof
    key-down      of 1 web-scroll endof
    key-page-up   of 2 web-rows - web-scroll endof
    key-page-down of web-rows 2 - web-scroll endof
    bl            of web-rows 2 - web-scroll endof
    key-home      of line-count negate web-scroll endof
    key-end       of line-count web-scroll endof
    key-copy      of copy-rows endof
    key-backspace of ['] go-back web-try endof
    key-switch    of next-window endof
    key-download  of download-page endof
    key-home-page of ['] open-home web-try endof
    key-lessons   of ['] open-lessons web-try endof
  endcase ;
: web-close ( -- ) true to closed ;
items: web-file-items
  key-download   presses: Download page...|Ctrl-S
  ' web-close    runs: Close
items: web-edit-items
  key-copy       presses: Copy|Ctrl-C
  ' select-all-rows runs: Select all
items: web-go-items
  key-backspace  presses: Back|Backspace
  key-home-page  presses: Documentation|Ctrl-D
  key-lessons    presses: Lessons|Ctrl-L
  key-switch     presses: Next window|Ctrl-W
: draw-web-menus ( -- )
  web-frame window-width @ menu-bar
  s" File" menu if web-file-items ['] web-key menu-items then
  s" Edit" menu if web-edit-items ['] web-key menu-items then
  s" Go" menu if web-go-items ['] web-key menu-items then ;

: change-columns ( n -- ) select-nothing  to columns  lay-out-again ;
: fit-web ( -- )
  480 300 web-frame resizable
  web-frame window-width @ 56 - char-size /  dup columns <> if change-columns else drop then
  web-frame window-height @ web-bar - bar-height - title-height - 44 - line-height / to web-rows  0 web-scroll ;

\ Images that move: only those on the screen do, and all lines of one show the same picture.
: move-images { | line entry -- }
  line-count web-top @ web-rows + min  web-top @ ?do
    i web-line to line
    line image-line? if
      line image-of place-image @ to entry
      entry image-moves @ if
        entry image-moves @ move-on if 1 entry image-picture +! then
        entry image-moves @ until-next if frame-in then
      then
    then
  loop ;

: web-window ( -- )
  fit-web
  web-title c@ if web-title count else s" Web" then web-frame window
  check-loading
  web-frame key-for? if ui-key web-key  0 to ui-key then
  bar-height +to origin-y
  s" Back" 10 14 90 32 button if ['] go-back web-try then
  web-address 110 14 columns text-width 200 - text-field if
    ['] open-typed web-try  web-frame to focus then
  fetching if s" Stop" else s" Go" then
  columns text-width 80 - 14 90 32 button if
    fetching if stop-loading else ['] open-typed web-try then then
  wheel-here 3 * web-scroll
  web-top line-count web-rows columns text-width 28 + web-bar web-rows line-height * scrollbar
  move-images draw-page  web-frame tell-copies
  \ Where a link under the mouse leads to is more interesting.
  link-under if link-under link-says else
    selected? web-status c@ 0= and if s" Ctrl-C copies the selected text." else
    web-status c@ 0= fetched-image 0<> and if s" Loading images" else web-status count then then
  then columns min
  12 web-bar web-rows line-height * + 14 + label
  bar-height negate +to origin-y  draw-web-menus ;

: fit-screen ( -- ) \ the window, to what there is room for
  screen-width 120 - char-size / 72 min to columns
  screen-height 270 - line-height / 30 min to web-rows
  columns text-width 56 + web-frame window-width !
  web-rows line-height * web-bar + bar-height + title-height + 44 + web-frame window-height ! ;
: begin-web ( -- ) \ Words tried in the kernel may have changed the variables that this process starts with.
  page-memory start-page fit-screen  selects-page
  0 to image-count  0 to place-count  0 to places-used  0 to fetched-image  field-colour to image-background  true to any-kind?    \ also images
  forget-folds  0 wanted-place c!  false to examples?  0 to raw  0 to shown-raw  0 to page-start  fetch-nothing to fetch-step  0 to connection  0 to secure-connection  false to fetching  0 to past-count
  web-url clear-field  web-address clear-field  0 web-status c!  0 web-top ! ;
: show-web ( -- ) begin-web  ['] web-window draw-with  web-address to focus ;
: show-pages ( xt -- ) \ The documentation and the lessons are applications of their own in the menu.
  show-web  web-try  web-frame to focus ;
: show-documentation ( -- ) ['] open-home show-pages ;
: show-lessons ( -- ) ['] open-lessons show-pages ;

: open-address ( text length -- )
  fetching abort" a page is still loading"
  2dup web-address set-field  set-address false start-loading ;
: open-page ( address length -- ) open-address  web-frame to focus ;

export show-web open-page show-documentation show-lessons
