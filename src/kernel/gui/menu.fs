\ Applications, and the menu bar at the top of the desktop that starts them.
\
\ An application is a word that has been registered under a name. For each, there are
\ the word, a second word that gets it and starts it, and the name. There can be a third word that opens a file.

24 constant max-title
structure
  cell: entry-word
  cell: entry-starter
  cell: entry-opener                     \ a word that gets a text, such as the name of a file, or 0
  max-title 8 + bytes: entry-title
end-structure application-size
24 application-size table: application
0 application constant applications
0 value application-count
create app-title max-title 1+ allot      \ see app-files.fs

: application-title ( n -- text length ) application entry-title count ;
: find-application  ( title length -- n | -1 )
  application-count 0 ?do
    2dup i application-title text= if 2drop i unloop exit then
  loop 2drop -1 ;

\ Fills in an entry of a menu.
: fill-entry ( xt starter title length entry -- )
  >r  0 r@ entry-opener !  r@ entry-title place-text  r@ entry-starter !  r> entry-word ! ;

\ One with the same name is replaced, so that a program can be loaded again.
: register ( xt starter title length -- )
  alone  dup 1 max-title 1+ within 0=
  abort" an application needs a name of 1 to 24 characters"
  2dup find-application dup 0< if
    drop application-count  1 +to application-count
  then ['] application need-entry fill-entry ;

: check-application ( title length -- entry )
  find-application dup 0< abort" there is no application of that name"  application ;
: opens-with ( xt title length -- ) check-application entry-opener !  part-of-program ;   \ xt: text length --

\ The rest of the line, without blanks around it
: rest-of-line ( -- text length )
  10 parse trim ;

\ A window is only shown, and can have a process of its own. A command runs in the first task like one that was typed,
\ so it can take its time, print, and use the whole screen with RUN-UI.
0 value started                          \ the command that runs
: run-started ( -- )
  started execute  0 transcript nip if cr then ;
: start-command ( xt -- )
  show-forth-word execute
  busy? if drop ." A command is still running." cr exit then
  to started ['] run-started job ! ;

: window-app  ( xt "title" -- ) ['] show-window rest-of-line register part-of-program ;
: process-app ( xt "title" -- ) ['] open-app rest-of-line register part-of-program ;
: command-app ( xt "title" -- ) ['] start-command rest-of-line register part-of-program ;
: unregister ( title length -- )
  alone find-application dup 0<
  abort" there is no application of that name"
  -1 +to application-count
  application-count swap ?do i 1+ application i application application-size move loop
  application-count application application-size erase ;  \ so that FORGET can free it
: drop-app ( "title" -- ) rest-of-line unregister part-of-program ;

' draw-demo ' open-app s" Widgets" register

\ A second menu is for the computer itself. Its entries look the same, but programs do not
\ change them.

2 application-size table: system-entry
0 value system-count
: system-command ( xt title length -- )
  ['] start-command -rot
  system-count ['] system-entry need-entry fill-entry
  1 +to system-count ;

\ The menu bar. It is drawn after all windows and acts like one that is always on top.
\ The number that stands for it among the windows is the address of the list.

max-title 2 + text-width constant menu-width
0 value menu-open                        \ the table with the entries of the open menu, or 0
0 value menu-count                       \ how many these are
0 value menu-x

: on-top ( -- ) mouse-x mouse-y inside? if applications to top-so-far then ;
: menu-title { entries size title length x -- }
  x 0 length 2 + text-width bar-height place
  mouse-pressed hover? and if
    entries menu-open = if 0 else entries then to menu-open
  then
  entries menu-open = if
    size to menu-count  rx to menu-x  pressed-colour rect box
  else hover? if hover-colour rect box then then
  title length text-colour centred ;

\ Letting go of the mouse chooses, so both clicking twice and dragging work.
: start-entry ( entry -- )
  0 to menu-open  dup entry-word @ swap entry-starter @ catch if drop then ;
\ A menu that is too long for the screen goes on in another column.
: menu-rows ( -- n ) screen-height bar-height - row-height / 1 max ;
: menu-row ( n -- )
  dup menu-rows /mod menu-width * menu-x +  swap row-height * bar-height +  menu-width row-height place
  menu-open execute
  hover? if hover-colour else field-colour then rect box
  dup entry-title count text-colour rx char-size + ry 4 + draw-text
  mouse-released hover? and if start-entry else drop then ;
: draw-menu ( -- )
  menu-x bar-height  menu-count menu-rows 1- + menu-rows / menu-width *  menu-count menu-rows min row-height *  place on-top
  rect
  \ Choosing an entry closes the menu.
  menu-count 0 ?do menu-open if i menu-row then loop
  rect! edge-colour rect frame ;

: draw-menu-bar ( -- )
  applications to current-window  0 to origin-x  0 to origin-y
  mouse-pressed press-window applications <> and if 0 to menu-open then
  0 0 screen-width bar-height place on-top
  window-colour rect box
  edge-colour 0 bar-height 1- screen-width 1 box
  ['] application application-count s" Applications" 0 menu-title
  ['] system-entry system-count s" System" 14 text-width menu-title
  menu-open if draw-menu then ;
