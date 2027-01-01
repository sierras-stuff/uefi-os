\ The page viewer: its window, and going from page to page. All of this runs in a process.

64 constant web-bar                      \ height of what is between the menu bar and the page
26 value web-rows
40 60 1176 640 window: web-frame
url-size field: web-url                  \ of the page that is shown
url-size field: web-address              \ what is typed
variable web-top                         \ the first line that is visible
false value fetching
create web-status 65 allot  0 web-status c!
: web-say ( text length -- ) 64 min web-status place-text ;

\ ---- The pages before this one

url-size 3 cells + 7 + 8 / 8 * constant past-size
16 past-size table: past-page            \ fields
0 value past-count
false value going-back
: remember-page ( -- )
  web-url field-text nip 0= if exit then
  past-count ['] past-page need-entry  url-size over !  web-url field-text rot set-field  1 +to past-count ;

\ ---- Loading a page. The old one stays until the new one is there.

: html? ( -- flag )
  s" content-type" head-line dup 0= if 2drop true exit then
  2dup s" text/html" starts? if 2drop true exit then
  2dup s" application/xhtml" starts? if 2drop true exit then
  s" text/" starts? 0= abort" that is not a text"  false ;
\ The answer of the server arrives in memory of its own, as the links of the page that is shown still point
\ into the old one. Then the two change places.
0 value shown-raw  0 value shown-length  0 value shown-room
0 value page-start  0 value page-length  \ the page without what the server says about it
false value page-is-html
false value page-cut                     \ whether there is more of it
: show-raw ( -- )
  body to page-length to page-start  raw-cut to page-cut
  shown-raw raw to shown-raw to raw  shown-room raw-room to shown-room to raw-room
  raw-length to shown-length ;
: lay-out-page ( -- ) page-start page-length  page-is-html if read-html else read-plain then ;
: show-page ( html? -- )
  \ The address is remembered only now, as an error leaves everything as it was.
  going-back if -1 +to past-count else remember-page then
  show-raw
  web-target field-text web-url set-field  web-url field-text web-address set-field
  0 to line-count  0 web-top !
  to page-is-html  lay-out-page ;
: page-arrived ( -- )
  read-head  moved? if follow-move exit then
  false to fetching  html? show-page
  raw-cut if s" This is only the first part of the page." web-say exit then
  s" " web-say  web-code 200 = if exit then
  s" The server reports problem " web-say  web-code n>text web-status append-text ;
: give-up ( text length -- ) web-say  false to fetching  end-fetch ;
: check-loading ( -- ) \ in each frame
  fetching 0= if exit then
  ['] fetch-done? catch if last-error give-up exit then
  if ['] page-arrived catch if last-error give-up then then ;
: start-loading ( back? -- ) \ of WEB-TARGET
  to going-back  0 to moves  begin-fetch  true to fetching  s" Loading" web-say ;
: stop-loading ( -- ) s" stopped" give-up ;

\ An error here is about the address, and is shown in the window.
: web-try ( xt -- ) fetching if drop exit then catch if last-error web-say then ;
: open-typed ( -- ) web-address field-text set-target  false start-loading ;
: go-back ( -- )
  past-count 0= if exit then
  past-count 1- past-page field-text set-target  true start-loading ;
0 value chosen-link
: open-link ( -- )
  chosen-link link-address
  2dup s" #" starts? if 2drop exit then  \ a place on the same page
  web-url field-text web-base set-field  follow-link  false start-loading ;

\ ---- Saving the page that is shown, as the server sent it

0 value save-answer                      \ a word for the answer, which asks again after an error
: ask-page-name ( question length -- ) s" Download|Cancel" true save-answer ask-user ;
: save-page ( name length -- )
  web-url field-text 2swap name-for-file
  page-start page-length download-name count -1 write-over      \ An existing file stays as it is.
  s" saved " web-say  download-name count 50 min web-status append-text ;
: page-named ( name length choice -- flag )
  if 2drop true exit then
  ['] save-page catch if 2drop s" " ask-page-name then true ;
' page-named to save-answer
: download-page ( -- )
  web-url field-text nip 0= if s" There is no page yet." web-say exit then
  page-cut if s" This page is too long here. Use the command download." web-say exit then
  s" Save the page under which name? Without one, it gets the name in its address." ['] ask-page-name catch
  if 2drop last-error web-say then ;

\ ---- Drawing

: web-scroll ( n -- ) web-top @ +  line-count web-rows - min 0 max web-top ! ;
: mark-at ( n -- mark ) 4 * web-marks + l@ ;
: mark-colour ( mark -- colour )
  dup mark-link and if drop accent-colour else
    mark-heading and if $a03020 else text-colour then then ;
: same-marks { start end | place first -- n } \ how many characters from START on have the same one
  start mark-at to first  start to place
  begin 1 +to place  place end < if place mark-at first = else false then while repeat
  place start - ;
: draw-part { start length x y | marks -- }
  start mark-at to marks
  marks mark-link and if accent-colour x y 17 + length text-width 1 box then
  start web-text + length  marks mark-colour  x y draw-text ;
: draw-line { n row | line x y start end length -- }
  n web-line to line
  line line-indent w@ text-width rx + to x  row line-height * ry + to y
  line l@ to start  start line line-length w@ + to end
  begin start end < while
    start end same-marks to length  start length x y draw-part
    length +to start  length text-width +to x
  repeat ;

: link-here { | line column -- n | 0 } \ under the mouse
  mouse-y ry - line-height / web-top @ + dup line-count >= if drop 0 exit then
  web-line to line  mouse-x rx - char-size / line line-indent w@ - to column
  column line line-length w@ u< 0= if 0 exit then
  line l@ column + mark-at mark-link and ;
0 value link-under
: draw-page ( -- )
  16 web-bar columns text-width web-rows line-height * place
  mouse-pressed hover? and if web-frame to focus then
  clicked? if link-here ?dup if to chosen-link ['] open-link web-try
  then then
  hover? if link-here else 0 then to link-under
  rect  focus web-frame = pane  rect!
  web-rows 0 do i web-top @ + dup line-count < if i draw-line else drop then loop ;

19 constant key-download                 \ Ctrl-S
: web-key ( key -- )
  case
    key-up        of -1 web-scroll endof
    key-down      of 1 web-scroll endof
    key-page-up   of 2 web-rows - web-scroll endof
    key-page-down of web-rows 2 - web-scroll endof
    bl            of web-rows 2 - web-scroll endof
    key-home      of line-count negate web-scroll endof
    key-end       of line-count web-scroll endof
    key-backspace of ['] go-back web-try endof
    key-switch    of next-window endof
    key-download  of download-page endof
  endcase ;
: web-close ( -- ) true to closed ;
items: web-file-items
  key-download   presses: Download page...|Ctrl-S
  ' web-close    runs: Close
items: web-go-items
  key-backspace  presses: Back|Backspace
  key-switch     presses: Next window|Ctrl-W
: draw-web-menus ( -- )
  web-frame window-width @ menu-bar
  s" File" menu if web-file-items ['] web-key menu-items then
  s" Go" menu if web-go-items ['] web-key menu-items then ;

\ Another width needs other lines. The place in the page stays about the same.
: change-columns { new | top lines -- }
  web-top @ to top  line-count to lines  new to columns
  page-start if lay-out-page  top line-count lines 1 max */ web-top ! then ;
: fit-web ( -- )
  480 300 web-frame resizable
  web-frame window-width @ 56 - char-size /  dup columns <> if change-columns else drop then
  web-frame window-height @ web-bar - bar-height - title-height - 44 - line-height / to web-rows  0 web-scroll ;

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
  draw-page
  \ Where a link under the mouse leads to is more interesting.
  link-under if link-under link-address columns min else web-status count columns min then
  12 web-bar web-rows line-height * + 14 + label
  bar-height negate +to origin-y  draw-web-menus ;

: fit-screen ( -- ) \ the window, to what there is room for
  screen-width 120 - char-size / 72 min to columns
  screen-height 270 - line-height / 30 min to web-rows
  columns text-width 56 + web-frame window-width !
  web-rows line-height * web-bar + bar-height + title-height + 44 + web-frame window-height ! ;
: begin-web ( -- ) \ Words tried in the kernel may have changed the variables that this process starts with.
  page-memory start-page fit-screen
  0 to raw  0 to shown-raw  0 to page-start  fetch-nothing to fetch-step  0 to connection  false to fetching  0 to past-count
  web-url clear-field  web-address clear-field  0 web-status c!  0 web-top ! ;
: show-web ( -- ) begin-web  ['] web-window draw-with  web-address to focus ;

: open-address ( text length -- )
  fetching abort" a page is still loading"
  2dup web-address set-field  set-target false start-loading ;
: open-page ( address length -- ) open-address  web-frame to focus ;

export show-web open-page
