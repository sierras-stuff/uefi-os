\ What the menus of the desktop contain: the applications, and commands for the computer. The desktop draws them
\ (user/desktop/menu-bar.fs).
\
\ An application is a word that has been registered under a name. For each, there are
\ the word, a second word that gets it and starts it, and the name. There can be a third word that opens a file.
\ Each belongs to a category. The menu Applications has a submenu for every category that is in use, except for that of the
\ system, which has a menu of its own.

24 constant max-title
structure
  cell: entry-word
  cell: entry-starter
  cell: entry-opener                     \ a word that gets a text, such as the name of a file, or 0
  cell: entry-category                   \ its number
  max-title 8 + bytes: entry-title
end-structure application-size
24 application-size table: application
0 value application-count
create app-title max-title 1+ allot      \ see app-files.fs

: application-title ( n -- text length ) application entry-title count ;
: find-application  ( title length -- n | -1 )
  application-count 0 ?do
    2dup i application-title text= if 2drop i unloop exit then
  loop 2drop -1 ;

\ ---- Categories. They keep their numbers, also while nothing is in them.

max-title constant max-category
8 max-category 8 + table: category       \ the names
0 value category-count
: category-of { name length -- n } \ adds one that is new
  category-count 0 ?do i category count name length text= if i exit then loop
  length 1 max-category 1+ within 0= abort" a category needs a name of 1 to 24 characters"
  name length category-count ['] category need-entry place-text
  category-count  1 +to category-count ;
s" System" category-of constant system-category         \ also has the commands for the computer
s" Programs" category-of constant other-category        \ for what has not named one
: entries-in { category -- n } 0 application-count 0 ?do i application entry-category @ category = if 1+ then loop ;

\ The desktop needs the names of all submenus in each frame, so they are only collected after a change. For each, there are the
\ number of the menu and the counted name.
mail-size buffer: titles  0 value titles-length
: add-title { n | name -- }
  n category to name
  titles-length 9 + name c@ + mail-size > if exit then
  n 1+ titles titles-length + !  name count titles titles-length + cell+ place-text
  name c@ 9 + +to titles-length ;
: next-category { last | best -- n | -1 } \ the next one in alphabetical order, or the first one after -1
  -1 to best
  category-count 0 ?do
    i system-category =  i other-category = or  i entries-in 0= or 0= if
      last 0< if true else last category count i category count name-before? then
      best 0< if true else i category count best category count name-before? then and if i to best then
    then
  loop best ;
: collect-titles ( -- )
  0 to titles-length
  -1 begin next-category dup 0< 0= while dup add-title repeat drop
  other-category entries-in if other-category add-title then ;
collect-titles
: menu-titles ( -- text length ) titles titles-length ;

\ Fills in an entry of a menu.
: fill-entry ( xt starter title length entry -- )
  >r  0 r@ entry-opener !  r@ entry-title place-text  r@ entry-starter !  r> entry-word ! ;

\ One with the same name is replaced, so that a program can be loaded again.
: register ( xt starter title length -- )
  alone  dup 1 max-title 1+ within 0=
  abort" an application needs a name of 1 to 24 characters"
  2dup find-application dup 0< if
    drop application-count  1 +to application-count
    other-category over ['] application need-entry entry-category !
  then ['] application need-entry fill-entry  collect-titles ;

: check-application ( title length -- entry )
  find-application dup 0< abort" there is no application of that name"  application ;
: opens-with ( xt title length -- ) check-application entry-opener !  part-of-program ;   \ xt: text length --

: set-category ( category length title length -- ) check-application >r category-of r> entry-category !  collect-titles ;
: in-category ( category length title length -- ) set-category part-of-program ;

\ The rest of the line, without blanks around it
: rest-of-line ( -- text length )
  10 parse trim ;

\ A command runs in the first task like one that was typed,
\ so it can take its time, print, and use the whole screen with RUN-UI.
0 value started                          \ the command that runs
: run-started ( -- )
  started execute  0 transcript nip if cr then ;
: start-command ( xt -- )
  show-forth-word execute
  busy? if drop ." A command is still running." cr exit then
  to started ['] run-started job ! ;

\ The two names mean the same.
: window-app  ( xt "title" -- ) ['] open-app rest-of-line register part-of-program ;
: process-app ( xt "title" -- ) ['] open-app rest-of-line register part-of-program ;
: command-app ( xt "title" -- ) ['] start-command rest-of-line register part-of-program ;
: unregister ( title length -- )
  alone find-application dup 0<
  abort" there is no application of that name"
  -1 +to application-count
  application-count swap ?do i 1+ application i application application-size move loop
  application-count application application-size erase    \ so that FORGET can free it
  collect-titles ;
: drop-app ( "title" -- ) rest-of-line unregister part-of-program ;

\ The menu of the system also has commands for the computer itself. Their entries look the same, but programs do not
\ change them.

2 application-size table: system-entry
0 value system-count
: system-command ( xt title length -- )
  ['] start-command -rot
  system-count ['] system-entry need-entry fill-entry
  1 +to system-count ;

\ ---- What the desktop uses. The number of a menu is one more than that of its category, as 0 means that none is open.

system-category 1+ constant system-menu
: menu-size { menu -- n } menu 1- entries-in  menu system-menu = if system-count + then ;
: menu-entry { n menu -- entry }
  application-count 0 ?do
    i application entry-category @ menu 1- = if n 0= if i application exit then  -1 +to n then
  loop n system-entry ;
: entry-name ( n menu -- text length ) menu-entry entry-title count ;
: start-entry ( n menu -- ) menu-entry  dup entry-word @ swap entry-starter @ catch if drop then ;

export max-title system-menu menu-titles menu-size entry-name start-entry
export in-category
