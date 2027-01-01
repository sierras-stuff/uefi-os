\ What the menus of the desktop contain: the applications, and commands for the computer. The desktop draws them
\ (kernel/desktop/menu-bar.fs).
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

\ ---- What the desktop uses. Both menus have a number.

1 constant applications-menu  2 constant system-menu
: menu-size ( menu -- n ) system-menu = if system-count else application-count then ;
: menu-entry ( n menu -- entry ) system-menu = if system-entry else application then ;
: entry-name ( n menu -- text length ) menu-entry entry-title count ;
: start-entry ( n menu -- ) menu-entry  dup entry-word @ swap entry-starter @ catch if drop then ;

export max-title applications-menu system-menu menu-size entry-name start-entry
