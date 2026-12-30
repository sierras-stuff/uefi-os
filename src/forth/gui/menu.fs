\ Applications, and the menu bar at the top of the desktop that starts them.
\
\ An application is a word that has been registered under a name. For each, there are
\ the word, a second word that gets it and starts it, and the name.

24 constant max-applications
24 constant max-title
6 cells constant application-size
create applications max-applications application-size * allot
0 value application-count

: application ( n -- address ) application-size * applications + ;
: application-title ( n -- text length ) application 2 cells + count ;
: find-application  ( title length -- n | -1 )
  application-count 0 ?do
    2dup i application-title text= if 2drop i unloop exit then
  loop 2drop -1 ;

\ One with the same name is replaced, so that a program can be loaded again.
: register ( xt starter title length -- )
  alone  dup 1 max-title 1+ within 0=
  abort" an application needs a name of 1 to 24 characters"
  2dup find-application dup 0< if
    drop application-count dup max-applications =
    abort" there are too many applications"
    1 +to application-count
  then application >r
  r@ 2 cells + place-text  r@ cell+ !  r> ! ;

\ The rest of the line, without blanks around it
: rest-of-line ( -- text length )
  10 parse
  begin dup if over c@ bl <= else false then while 1- swap 1+ swap repeat
  begin dup if 2dup + 1- c@ bl <= else false then while 1- repeat ;
\ SAVE has to keep the line with this, although it defines nothing.
: part-of-program ( -- ) 1 definition-changes +! ;

\ A window is only shown. A command runs in the first task like one that was typed,
\ so it can take its time, print, and use the whole screen with RUN-UI.
0 value started                          \ the command that runs
: run-started ( -- )
  started execute  0 transcript nip if cr then ;
: start-command ( xt -- )
  show-forth-word execute
  busy? if drop ." A command is still running." cr exit then
  to started ['] run-started job ! ;

: window-app  ( xt "title" -- ) ['] show-window rest-of-line register part-of-program ;
: command-app ( xt "title" -- ) ['] start-command rest-of-line register part-of-program ;
: unregister ( title length -- )
  alone find-application dup 0<
  abort" there is no application of that name"
  application dup application-size + swap
  over application-count application swap - move
  -1 +to application-count
  application-count application application-size erase ;  \ so that FORGET can free it
: drop-app ( "title" -- ) rest-of-line unregister part-of-program ;

\ The menu bar. It is drawn after all windows and acts like one that is always on top.
\ The number that stands for it among the windows is the address of the list.

28 constant bar-height
24 constant row-height
max-title 2 + text-width constant menu-width
false value menu-open

: on-top ( -- ) mouse-x mouse-y inside? if applications to top-so-far then ;
: menu-title ( -- )
  s" Applications"  0 0 2 pick 2 + text-width bar-height place
  mouse-pressed hover? and if menu-open 0= to menu-open then
  menu-open if pressed-colour rect box else
    hover? if hover-colour rect box then then
  text-colour centred ;

\ Letting go of the mouse chooses, so both clicking twice and dragging work.
: start-application ( n -- )
  false to menu-open
  application dup @ swap cell+ @ catch if drop then ;
: menu-row ( n -- )
  0 over row-height * bar-height + menu-width row-height place
  hover? if hover-colour else field-colour then rect box
  dup application-title text-colour rx char-size + ry 4 + draw-text
  mouse-released hover? and if start-application else drop then ;
: draw-menu ( -- )
  0 bar-height menu-width application-count row-height * place on-top
  rect  application-count 0 ?do i menu-row loop
  rect! edge-colour rect frame ;

: draw-menu-bar ( -- )
  applications to current-window  0 to origin-x  0 to origin-y
  mouse-pressed press-window applications <> and if false to menu-open then
  0 0 screen-width bar-height place on-top
  window-colour rect box
  edge-colour 0 bar-height 1- screen-width 1 box
  menu-title  menu-open if draw-menu then ;
