\ The page viewer: its window, and going from page to page.

64 constant web-bar                      \ height of what is above the page
26 value web-rows
40 60 1176 640 window: web-frame
url-size field: web-address              \ what is typed
variable web-top                         \ the first line that is visible
false value fetching
create web-status 65 allot  0 web-status c!
: web-say ( text length -- ) 64 min web-status place-text ;

\ ---- The pages before this one

16 constant max-past
url-size 3 cells + 7 + 8 / 8 * constant past-size
create past max-past past-size * allot
0 value past-count
false value going-back
: past-page ( n -- field ) past-size * past + ;
: remember-page ( -- )
  web-url field-text nip 0= if exit then
  past-count max-past = if
    1 past-page 0 past-page max-past 1- past-size * move  -1 +to past-count then
  past-count past-page url-size over !  web-url field-text rot set-field  1 +to past-count ;

\ ---- Fetching has a task of its own, so that the desktop does not have to wait. The old page
\ stays until the new one is there.

: html? ( -- flag )
  s" content-type" head-line dup 0= if 2drop true exit then
  2dup s" text/html" starts? if 2drop true exit then
  2dup s" application/xhtml" starts? if 2drop true exit then
  s" text/" starts? 0= abort" that is not a text"  false ;
: show-page ( html? -- )
  \ The address is remembered only now, as an error leaves everything as it was.
  going-back if -1 +to past-count else remember-page then
  raw shown-raw to raw to shown-raw
  web-target field-text web-url set-field  web-url field-text web-address set-field
  0 to line-count  0 web-top !
  raw-body raw-length shown-raw + over -  rot if read-html else read-plain then ;
: (load) ( -- )
  fetch html? show-page
  raw-cut if s" This is only the first part of the page." web-say exit then
  s" " web-say  web-code 200 = if exit then
  s" The server reports problem " web-say  web-code n>text web-status append-text ;
: load-task ( -- )
  ['] (load) catch if last-error web-say then  false to fetching ;
: start-loading ( back? -- ) \ of WEB-TARGET
  to going-back  false to web-stop  true to fetching
  s" Loading" web-say  ['] load-task start-task drop ;

\ An error here is about the address, and is shown in the window.
: web-try ( xt -- ) fetching if drop exit then catch if last-error web-say then ;
: open-typed ( -- ) web-address field-text set-target  false start-loading ;
: go-back ( -- )
  past-count 0= if exit then
  past-count 1- past-page field-text set-target  true start-loading ;
0 value chosen-link
: open-link ( -- )
  chosen-link web-link dup @ swap cell+ @
  2dup s" #" starts? if 2drop exit then  \ a place on the same page
  web-url field-text web-base set-field  follow-link  false start-loading ;

\ ---- Drawing

: web-scroll ( n -- ) web-top @ +  line-count web-rows - min 0 max web-top ! ;
: mark-at ( n -- mark ) 2* web-marks + w@ ;
: mark-colour ( mark -- colour )
  dup mark-link and if drop accent-colour else
    mark-heading and if $a03020 else text-colour then then ;
: same-marks ( start end -- n ) \ how many characters from START on have the same one
  over mark-at -rot over - 1 max         \ mark start length
  dup 1 ?do over i + mark-at 3 pick <> if drop i leave then loop  nip nip ;
: draw-part ( start length x y -- )
  >r >r over mark-at                     \ start length mark
  dup mark-link and if accent-colour r> r> 2dup >r >r 17 + 4 pick text-width 1 box then
  mark-colour  rot web-text + -rot  r> r> draw-text ;
: draw-line ( n row -- )
  line-height * ry + swap web-line       \ y line
  dup line-indent w@ text-width rx + swap
  dup l@ swap line-length w@ over +      \ y x start end
  begin 2dup < while
    2dup same-marks                      \ y x start end length
    2 pick over 5 pick 7 pick draw-part
    rot over + -rot                      \ y x start end length, with START moved on
    >r rot r> text-width + -rot
  repeat 2drop 2drop ;

: link-here ( -- n | 0 ) \ under the mouse
  mouse-y ry - line-height / web-top @ + dup line-count >= if drop 0 exit then
  web-line  mouse-x rx - char-size /  over line-indent w@ -          \ line column
  2dup swap line-length w@ u< 0= if 2drop 0 exit then
  swap l@ + mark-at mark-link and ;
0 value link-under
: draw-page ( -- )
  16 web-bar columns text-width web-rows line-height * place
  mouse-pressed hover? and if web-text to focus then
  clicked? if link-here ?dup if to chosen-link ['] open-link web-try
  then then
  hover? if link-here else 0 then to link-under
  rect  focus web-text = pane  rect!
  web-rows 0 do i web-top @ + dup line-count < if i draw-line else drop then loop ;

: web-key ( key -- )
  case
    key-up        of -1 web-scroll endof
    key-down      of 1 web-scroll endof
    key-page-up   of 2 web-rows - web-scroll endof
    key-page-down of web-rows 2 - web-scroll endof
    bl            of web-rows 2 - web-scroll endof
    key-home      of max-lines negate web-scroll endof
    key-end       of max-lines web-scroll endof
    key-backspace of ['] go-back web-try endof
    key-switch    of show-forth endof
  endcase ;

: web-window ( -- )
  web-title c@ if web-title count else s" Web" then web-frame window
  web-text key-for? if ui-key web-key  0 to ui-key then
  s" Back" 10 14 90 32 button if ['] go-back web-try then
  web-address 110 14 columns text-width 200 - text-field if
    ['] open-typed web-try  web-text to focus then
  fetching if s" Stop" else s" Go" then
  columns text-width 80 - 14 90 32 button if
    fetching if true to web-stop else ['] open-typed web-try then then
  wheel-here 3 * web-scroll
  web-top line-count web-rows columns text-width 28 + web-bar web-rows line-height * scrollbar
  draw-page
  \ Where a link under the mouse leads to is more interesting.
  link-under if link-under web-link dup @ swap cell+ @ 64 min else web-status count then
  12 web-bar web-rows line-height * + 14 + label ;

: fit-screen ( -- ) \ the window, to what there is room for
  screen-width 120 - char-size / 72 min to columns
  screen-height 240 - line-height / 30 min to web-rows
  columns text-width 56 + web-frame window-width !
  web-rows line-height * web-bar + title-height + 44 + web-frame window-height ! ;
: show-web ( -- )
  columns 0= if fit-screen then
  ['] web-window show-window
  web-url field-text nip if web-text else web-address then to focus ;
' show-web ' execute s" Web" register

: web ( "address" -- ) \ the window, with this page if there is one
  parse-name  fetching abort" a page is still loading"
  columns 0= if fit-screen then
  dup if 2dup web-address set-field set-target false start-loading else 2drop then
  show-web ;

public web
forth
