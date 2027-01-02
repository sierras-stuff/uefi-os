\ The window of Photos

80 50 760 560 window: photo-frame        \ also FOCUS for the keys
26 constant photo-state-height           \ for the text below the image
create photo-status 65 allot  0 photo-status c!          \ a message, until the next key
: photo-say ( text length -- ) 64 min photo-status place-text ;

: show-step ( step -- ) \ another image of the folder
  photo-name c@ 0= if drop exit then
  find-photo dup if load-photo else 2drop s" There is no other image in this direction." photo-say then ;
: try-step ( step -- ) ['] show-step catch if drop last-error photo-say then ;

\ ---- Opening one with a dialog. After an error, it comes again and shows the error.

0 value photo-answer                     \ the word for the answer
: ask-photo ( question length -- ) s" Open|Cancel" true photo-answer ask-user ;
: photo-answered ( name length choice -- flag )
  if 2drop true exit then
  ['] load-photo catch if 2drop s" " ask-photo then true ;
' photo-answered to photo-answer
15 constant key-open                     \ Ctrl-O
: choose-photo ( -- )
  busy? if s" a command is still running" photo-say exit then
  s" Open which image?" ['] ask-photo catch if 2drop last-error photo-say then ;

\ ---- Keys and menus

: larger   ( -- ) 1 middle zoom ;
: smaller  ( -- ) -1 middle zoom ;
: photo-key ( key -- )
  0 photo-status c!
  case
    key-right     of to-next try-step endof
    key-page-down of to-next try-step endof
    bl            of to-next try-step endof
    key-left      of to-previous try-step endof
    key-page-up   of to-previous try-step endof
    key-backspace of to-previous try-step endof
    key-home      of to-first try-step endof
    key-end       of to-last try-step endof
    [char] +      of larger endof
    [char] =      of larger endof
    [char] -      of smaller endof
    [char] 0      of whole-photo endof
    [char] 1      of real-size endof
    key-open      of choose-photo endof
    key-switch    of next-window endof
  endcase ;
\ The settings program can save this for the next start.
: photo-behind ( -- )
  photo-name c@ if photo-name count use-background  s" This image is the background now." photo-say then ;
: close-photos ( -- ) true to closed ;
items: photo-file-items
  key-open       presses: Open...|Ctrl-O
  ' photo-behind runs: Use as background
  ' close-photos runs: Close
items: photo-view-items
  char +         presses: Larger|+
  char -         presses: Smaller|-
  char 1         presses: Real size|1
  char 0         presses: Whole image|0
items: photo-go-items
  key-right      presses: Next|Right
  key-left       presses: Previous|Left
  key-home       presses: First|Home
  key-end        presses: Last|End
  key-switch     presses: Next window|Ctrl-W
: draw-photo-menus ( -- )
  photo-frame window-width @ menu-bar
  s" File" menu if photo-file-items ['] photo-key menu-items then
  s" View" menu if photo-view-items ['] photo-key menu-items then
  s" Go" menu if photo-go-items ['] photo-key menu-items then ;

\ ---- The image. The wheel changes its size, and dragging moves it.

0 value drag-from-x  0 value drag-from-y \ where the mouse was in the last frame
: area-mouse ( -- x y ) mouse-x rx -  mouse-y ry - ;
: use-mouse ( -- )
  mouse-pressed hover? and if photo-frame to focus  mouse-x to drag-from-x  mouse-y to drag-from-y then
  held? if
    drag-from-x mouse-x -  drag-from-y mouse-y -  move-view  mouse-x to drag-from-x  mouse-y to drag-from-y
  then
  hover? wheel-here 0<> and if wheel-here 0< if 1 else -1 then  area-mouse zoom then ;
$303030 constant behind-photo
: draw-photo ( -- )
  0 bar-height area-wide 2 + area-high place  behind-photo rect box
  photo 0= if
    photo-problem count dup 0= if 2drop s" Ctrl-O opens an image" then  $ffffff centred exit
  then
  1 +to rx  use-mouse  next-picture make-view
  view-pixels part-wide  rx margin-x +  ry margin-y +  part-wide part-high  draw-image ;

create photo-line 240 allot
: add-text ( text length -- ) photo-line append-text ;
: add-number ( n -- ) n>text add-text ;
: describe-photo ( -- text length )
  s" " photo-line place-text
  photo if
    photo-wide add-number s"  x " add-text photo-high add-number s" , " add-text  photo-kind count add-text
    s" , " add-text  same-size 100 * view-step 2/ + view-step / add-number s" %" add-text
    photo-damaged? if s" , a part of the file is missing or damaged" add-text then
  then photo-line count ;
create photo-title max-path 20 + allot
: title-text ( -- text length )
  s" Photos" photo-title place-text
  photo-name c@ if s" : " photo-title append-text  photo-name count photo-title append-text then  photo-title count ;
: fit-window ( -- )
  320 240 photo-frame resizable
  photo-frame window-width @ 2 -  photo-frame window-height @ title-height - bar-height - photo-state-height -
  2dup area-high <> swap area-wide <> or if to area-high to area-wide fit-photo else 2drop then ;
: draw-photos ( -- )
  fit-window  title-text photo-frame window
  photo-frame key-for? if ui-key photo-key  0 to ui-key then
  draw-photo
  photo-status c@ if photo-status count else describe-photo then
  area-wide char-size / 1- min  8 bar-height area-high + 5 + label
  draw-photo-menus ;

: begin-photos ( -- )
  0 to photo  0 to photo-moves  0 photo-name c!  0 photo-problem c!  0 photo-status c!  true to fitted?
  0 to view-pages  shown-view view-bytes erase
  screen-width 3 * 4 / photo-frame window-width !  screen-height 3 * 4 / photo-frame window-height ! ;
: show-photos ( -- ) begin-photos  ['] draw-photos draw-with  photo-frame to focus ;
: open-photo ( name length -- ) 0 photo-status c!  load-photo  photo-frame to focus ;

export show-photos open-photo
