\ The menu bar. It is drawn after all windows and acts like one that is always on top.

variable bar-window                      \ Its address stands for the bar among the windows.

max-title 2 + text-width constant menu-width
\ The bar has two menus. Applications has a submenu for each category, and that of the system has its entries directly.
\ In the kernel, menus have the number of their category plus one (kernel/gui/menu.fs).
-1 constant applications-menu
0 value menu-open                        \ system-menu, applications-menu, or 0
0 value menu-x
0 value submenu-open                     \ the number of the open submenu, or 0
0 value submenu-x  0 value submenu-y
: close-menus ( -- ) 0 to menu-open  0 to submenu-open ;

: on-top ( -- ) mouse-x mouse-y inside? if bar-window to top-so-far then ;
: open-menu ( menu -- ) to menu-open  0 to submenu-open ;
: menu-title { title length x menu -- }
  x 0 length 2 + text-width bar-height place
  mouse-pressed hover? and if menu menu-open = if 0 else menu then open-menu then
  \ Moving to another title with the button held opens that, as in the menus of windows.
  menu-open 0<> menu-open menu <> and hover? and mouse-down and if menu open-menu then
  menu menu-open = if
    rx to menu-x  pressed-colour rect box
  else hover? if hover-colour rect box then then
  title length text-colour centred ;

\ A menu that is too long for the screen goes on in another column. Menus begin further left or up if necessary.
: menu-rows ( -- n ) screen-height bar-height - row-height / 1 max ;
: fit-menu { entries x y | wide high -- x y width height }
  entries menu-rows 1- + menu-rows / menu-width * to wide
  entries menu-rows min row-height * to high
  x screen-width wide - 0 max min  y screen-height high - bar-height max min  wide high ;
: place-row ( n x y -- )
  { n x y } n menu-rows /mod menu-width * x +  swap row-height * y +  menu-width row-height place ;
: row-text ( text length colour -- ) rect box  text-colour rx char-size + ry 4 + draw-text ;

\ Letting go of the mouse chooses, so both clicking twice and dragging work. This closes the menus.
: choose-entry ( n menu -- ) close-menus start-entry ;
: entry-row { n menu x y -- }
  n x y place-row
  n menu entry-name  hover? if hover-colour else field-colour then row-text
  mouse-released hover? and if n menu choose-entry then ;
: draw-entries { menu x y | entries -- }
  menu menu-size to entries
  entries x y fit-menu 2over to y to x  place on-top
  rect  entries 0 ?do menu-open if i menu x y entry-row then loop
  rect! edge-colour rect frame ;

\ The system has the names of the categories in one text. For each, there are the number of its menu and the counted name.
: each-title { xt | at end n -- }        \ xt: text length menu n --
  menu-titles over + to end to at  0 to n
  begin at end u< while  at cell+ count at @ n xt execute  at cell+ c@ 9 + +to at  1 +to n repeat ;
0 value title-total
: count-title ( text length menu n -- ) 1+ to title-total 2drop drop ;

\ A submenu opens beside its category as soon as the mouse is there. With many entries, it can cover the list of categories,
\ which then must not notice the mouse.
: over-submenu? ( -- flag )
  submenu-open 0= if false exit then
  submenu-open menu-size submenu-x submenu-y fit-menu place  mouse-x mouse-y inside? ;
0 value covered?  0 value list-x
: category-row { title length menu n -- }
  n list-x bar-height place-row
  hover? covered? 0= and if menu to submenu-open  rx rw + to submenu-x  ry to submenu-y then
  title length  menu submenu-open = if hover-colour else field-colour then row-text
  s" >" text-colour rx rw + char-size 2 * - ry 4 + draw-text ;
: draw-categories ( -- )
  over-submenu? to covered?  0 to title-total ['] count-title each-title
  title-total menu-x bar-height fit-menu  3 pick to list-x  place on-top
  rect  ['] category-row each-title  rect! edge-colour rect frame
  submenu-open if
    \ The last application of this category can have gone.
    submenu-open menu-size if submenu-open submenu-x submenu-y draw-entries else 0 to submenu-open then
  then ;
: draw-menu ( -- ) menu-open applications-menu = if draw-categories else system-menu menu-x bar-height draw-entries then ;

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

: draw-titles ( -- )
  s" Applications" 0 applications-menu menu-title
  s" System" 14 text-width system-menu menu-title ;

: draw-menu-bar ( -- )
  bar-window to current-window  0 to origin-x  0 to origin-y
  mouse-pressed press-window bar-window <> and if close-menus then
  0 0 screen-width bar-height place on-top
  window-colour rect box
  edge-colour 0 bar-height 1- screen-width 1 box
  draw-titles
  draw-clock
  menu-open if draw-menu then ;
