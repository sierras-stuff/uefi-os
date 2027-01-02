\ Applications: words that are registered under a name, and the menu bar that starts them.
new
look-inside

\ The system has some of its own. A program can add its words, and replace them when it is
\ loaded again. The name is the rest of the line. SAVE has to keep such lines.
: title? ( title length -- flag ) find-application 0< 0= ;
T{ s" Forth" title? s" Editor" title? s" Snake" title? -> true true false }T
new
variable snakes
: snake 1 snakes +! ;
' snake window-app Snake
: snake 100 snakes +! ;
' snake window-app   Snake  
save game
look-inside
T{ s" Snake" find-application application @ ' snake = -> true }T
T{ application-count s" snake" find-application - -> 1 }T
T{ program-text nip s" game" read-file dup -rot free-file = -> true }T
new
delete game

\ Names and numbers of them that do not fit
' dup window-app
\ expect: error: an application needs a name of 1 to 24 characters
' dup window-app a name that is much too long for the menu
\ expect: error: an application needs a name of 1 to 24 characters
drop-app Nobody
\ expect: error: there is no application of that name
look-inside
\ There can be any number of them. Those that are left keep their places.
: many-more 100 0 do ['] snake ['] execute i n>text register loop ;
: drop-numbers 100 0 do i n>text unregister loop ;
application-count constant count-before
T{ many-more application-count count-before - s" 99" title? s" 50" find-application s" 49" find-application - -> 100 true 1 }T

\ Categories. A program is in Programs until it names another one. Categories without an application have no submenu. That of the system is not in the list, as it has a menu of its own.
: titles? ( -- text length ) \ with blanks between them
  { | at end -- }
  0 here c!  menu-titles over + to end to at
  begin at end u< while at cell+ count here append-text s"  " here append-text  at cell+ c@ 9 + +to at repeat here count ;
T{ titles? s" Files Graphics Help Internet Programming Programs " text= -> true }T
s" Games" s" Snake" in-category
T{ titles? s" Files Games Graphics Help Internet Programming Programs " text= -> true }T
T{ s" games" category-of s" Snake" check-application entry-category @ = -> true }T
\ It stays there if the program is loaded again.
' snake window-app Snake
T{ titles? s" Files Games Graphics Help Internet Programming Programs " text= -> true }T
s" " s" Snake" in-category
\ expect: error: a category needs a name of 1 to 24 characters
s" a name that is much too long" s" Snake" in-category
\ expect: error: a category needs a name of 1 to 24 characters
s" Games" s" Nobody" in-category
\ expect: error: there is no application of that name
s" Programs" s" Snake" in-category
\ With very many of them, those at the end are left out.
: category-name-for ( n -- text length ) n>text s" many categories " here place-text here append-text here count ;
: many-categories { n | -- } n 0 do i category-name-for s" Snake" in-category loop ;
T{ 30 many-categories category-count 30 > s" Programs" s" Snake" in-category titles-length 2048 < -> true true }T

\ The menu, without a mouse: MOUSE! says where it was pressed and where it is now. The
\ first frame after a press only notes what is under the mouse.
true canvas
: mouse! ( x y x y -- ) to mouse-y to mouse-x to press-y to press-x ;
: frame-with ( pressed? released? -- ) to mouse-released to mouse-pressed draw-menu-bar false to mouse-pressed false to mouse-released ;
: on-bar bar-window to top-window bar-window to press-window ;
: menu-of ( title length -- menu ) category-of 1+ ;
: title-at ( menu -- x ) system-menu = if 14 text-width 20 + else 20 then ;
: press-title ( menu -- ) title-at on-bar 10 over 10 mouse! true false frame-with false true frame-with ;
: press-bar applications-menu press-title ;
T{ press-bar menu-open applications-menu = submenu-open press-bar menu-open -> true 0 0 }T
\ Moving to the other title with the button held opens that menu.
: drag-to ( menu -- ) title-at 10 over 10 mouse! true to mouse-down false false frame-with false to mouse-down ;
T{ press-bar system-menu drag-to menu-open system-menu = system-menu press-title menu-open -> true 0 }T
\ The submenu of a category opens when the mouse is there, also without a button, and stays when the mouse moves into it.
\ A click on the category changes nothing.
: move-to ( x y -- ) 2dup mouse! false false frame-with ;
: let-go ( x y -- ) 2dup mouse! false true frame-with ;
0 value wanted-menu  0 value found-row
: note-row ( text length menu n -- ) swap wanted-menu = if to found-row else drop then 2drop ;
: menu-row-of ( menu -- n ) to wanted-menu -1 to found-row ['] note-row each-title found-row ;
: menu-row-y ( n -- y ) row-height * bar-height + 5 + ;
: open-category ( title length -- ) press-bar menu-of menu-row-of menu-x 20 + swap menu-row-y move-to ;
T{ s" Files" open-category submenu-open s" Files" menu-of = submenu-x menu-x - menu-width = -> true true }T
T{ menu-x 20 + s" Files" menu-of menu-row-of menu-row-y let-go submenu-open s" Files" menu-of = -> true }T
T{ submenu-x 20 + submenu-y 5 + move-to submenu-open s" Files" menu-of = -> true }T
T{ menu-x 20 + s" Help" menu-of menu-row-of menu-row-y move-to submenu-open s" Help" menu-of = press-bar menu-open submenu-open -> true 0 0 }T
\ Letting go on an entry starts it. A window opens, or comes to the top.
: place-in-menu { title length menu -- n }
  menu menu-size 0 ?do i menu entry-name title length text= if i exit then loop -1 ;
: entry-at { n | x y -- x y }            \ the place of an entry of the open submenu on the screen
  submenu-open menu-size submenu-x submenu-y fit-menu 2drop to y to x
  n menu-rows /mod menu-width * x + 20 + swap row-height * y + 5 + ;
: choose ( title length -- )             \ from the submenu Programs
  s" Programs" open-category  submenu-open place-in-menu entry-at let-go ;
s" Snake" choose
T{ newest-app ' snake = menu-open submenu-open -> true 0 0 }T
\ A press anywhere else closes the menu.
: press-away 0 to press-window 600 400 600 400 mouse! true false frame-with ;
T{ s" Programs" open-category press-away menu-open submenu-open -> 0 0 }T
\ With too many entries for one column, the submenu has another one beside it, and begins further up and to the left if necessary.
T{ s" Programs" open-category submenu-open menu-size menu-rows > -> true }T
: fits? { x y wide high -- flag } y high + screen-height <=  x 0=  x wide + screen-width <= or and ;
T{ submenu-open menu-size submenu-x submenu-y fit-menu fits? -> true }T
press-away
snakes @ constant snakes-before
T{ s" 99" choose menu-open snakes @ snakes-before - -> 0 100 }T
\ If a submenu covers the list of categories, only the submenu notices the mouse.
T{ s" Programs" open-category 0 to submenu-x menu-x 20 + 1 menu-row-y move-to submenu-open s" Programs" menu-of = -> true }T
press-away
T{ drop-numbers application-count count-before = s" 3" title? s" Forth" title? s" Snake" title? -> true false true true }T

\ The menu of the system also turns the computer off or restarts it, below its applications.
T{ s" Settings" system-menu place-in-menu 0< s" Restart" system-menu place-in-menu system-menu menu-size - -> false -2 }T
: choose-system ( title length -- )
  system-menu press-title  system-menu place-in-menu row-height * bar-height + 5 + menu-x 20 + swap 2dup mouse! false true frame-with ;
T{ s" Restart" choose-system menu-open job @ ' run-started = started ' reboot = -> 0 true true }T
0 job !
T{ s" Shut down" choose-system started ' shutdown = -> true }T
0 job !
\ A submenu whose last entry goes away closes.
s" Games" s" Snake" in-category
T{ s" Games" open-category submenu-open 0<> s" Programs" s" Snake" in-category 600 400 move-to submenu-open -> true 0 }T
press-away
\ With unsaved work, it asks. 3 is Cancel.
: unsaved ;
cr started execute
3
\ expect: Save what was defined at the prompt?
\ expect: The system goes on.
new
look-inside
\ No window can be dragged behind the bar.
50 50 200 100 window: w
bar-height to top-edge 0 to mouse-y w drag-window
T{ w cell+ @ -> 50 }T
0 w cell+ ! w drag-window
T{ w cell+ @ bar-height = -> true }T
\ The clock at the right of the bar, as chosen in the settings
0 value clock-before
: clock-length ( -- n ) -2000 uptime + to clock-read draw-clock clock-text c@ ;
T{ clock-choice to clock-before 1 to clock-choice clock-length clock-text 3 + c@ char : = -> 5 true }T
T{ 2 to clock-choice clock-length 6 > clock-text count + 1- c@ char m = clock-before to clock-choice -> true true }T
0 to top-edge
false canvas page

\ A command runs in the first task, and the Forth window shows what it prints.
default-words
: greet ." hello from the menu" ;
' greet command-app Greeting
gui
look-inside
cr ' greet start-command
\ expect: A command is still running.
T{ s" Greeting" find-application application dup @ swap cell+ @ drop to started 5 run-started -> 5 }T
console

\ FORGET can free a word once it has been dropped. Until then, the menu still starts it.
default-words
wordlist game  variable score  : play 1 score +! ;
' play window-app Play
default-words
forget game
look-inside
T{ s" Play" find-application application @ execute -> }T
drop-app Play
drop-app Greeting
drop-app Snake
T{ s" Play" title? s" Snake" title? -> false false }T
new
