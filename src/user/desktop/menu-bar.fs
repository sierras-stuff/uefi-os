\ The menu bar. It is drawn after all windows and acts like one that is always on top.

variable bar-window                      \ Its address stands for the bar among the windows.

max-title 2 + text-width constant menu-width
0 value menu-open                        \ the number of the open menu, or 0
0 value menu-x

: on-top ( -- ) mouse-x mouse-y inside? if bar-window to top-so-far then ;
: menu-title { title length x menu -- }
  x 0 length 2 + text-width bar-height place
  mouse-pressed hover? and if
    menu menu-open = if 0 else menu then to menu-open
  then
  menu menu-open = if
    rx to menu-x  pressed-colour rect box
  else hover? if hover-colour rect box then then
  title length text-colour centred ;

\ Letting go of the mouse chooses, so both clicking twice and dragging work.
: choose-entry ( n -- ) menu-open  0 to menu-open  start-entry ;
\ A menu that is too long for the screen goes on in another column.
: menu-rows ( -- n ) screen-height bar-height - row-height / 1 max ;
: menu-row ( n -- )
  dup menu-rows /mod menu-width * menu-x +  swap row-height * bar-height +  menu-width row-height place
  hover? if hover-colour else field-colour then rect box
  dup menu-open entry-name text-colour rx char-size + ry 4 + draw-text
  mouse-released hover? and if choose-entry else drop then ;
: draw-menu { | entries -- }
  menu-open menu-size to entries
  menu-x bar-height  entries menu-rows 1- + menu-rows / menu-width *  entries menu-rows min row-height *  place on-top
  rect
  \ Choosing an entry closes the menu.
  entries 0 ?do menu-open if i menu-row then loop
  rect! edge-colour rect frame ;

\ The clock at the right. Asking for the time takes longer than drawing it, so this happens once a second.
create clock-text 16 allot  0 clock-text c!
0 value clock-read  0 value clock-shown  \ when, and as which choice
: two-digits ( n -- ) dup 10 < if [char] 0 clock-text append-char then n>text clock-text append-text ;
: read-clock ( -- )
  time&date 2drop drop { seconds minutes hours }
  0 clock-text c!
  clock-choice 2 = if
    hours 12 mod dup 0= if drop 12 then n>text clock-text append-text
  else hours two-digits then
  [char] : clock-text append-char  minutes two-digits
  clock-choice 2 = if hours 12 < if s"  am" else s"  pm" then clock-text append-text then ;
: draw-clock ( -- )
  clock-choice 0= if exit then
  uptime clock-read - 1000 > clock-choice clock-shown <> or if read-clock  uptime to clock-read  clock-choice to clock-shown then
  clock-text count text-colour  screen-width clock-text c@ 1+ text-width -  6 draw-text ;

: draw-menu-bar ( -- )
  bar-window to current-window  0 to origin-x  0 to origin-y
  mouse-pressed press-window bar-window <> and if 0 to menu-open then
  0 0 screen-width bar-height place on-top
  window-colour rect box
  edge-colour 0 bar-height 1- screen-width 1 box
  s" Applications" 0 applications-menu menu-title
  s" System" 14 text-width system-menu menu-title
  draw-clock
  menu-open if draw-menu then ;
