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

\ The menu, without a mouse: MOUSE! says where it was pressed and where it is now. The
\ first frame after a press only notes what is under the mouse.
true canvas
: mouse! ( x y x y -- ) to mouse-y to mouse-x to press-y to press-x ;
: frame-with ( pressed? released? -- ) to mouse-released to mouse-pressed draw-menu-bar false to mouse-pressed false to mouse-released ;
: on-bar bar-window to top-window bar-window to press-window ;
: press-bar on-bar 20 10 20 10 mouse! true false frame-with false true frame-with ;
T{ press-bar menu-open applications-menu = press-bar menu-open -> true 0 }T
\ Letting go on an entry starts it. A window opens, or comes to the top.
: choose ( title length -- ) press-bar find-application row-height * bar-height + 5 + 20 swap 2dup mouse! false true frame-with ;
s" Snake" choose
T{ newest-app ' snake = menu-open -> true 0 }T
\ A press anywhere else closes the menu.
press-bar
0 to press-window 600 400 600 400 mouse! true false frame-with
T{ menu-open -> 0 }T
\ With too many entries for one column, the menu has another one beside it.
: choose-right ( title length -- )
  press-bar find-application menu-rows /mod menu-width * 20 + swap row-height * bar-height + 5 + 2dup mouse! false true frame-with ;
T{ press-bar menu-open menu-size menu-rows > menu-open 0<> -> true true }T
on-bar  0 to press-window 600 400 600 400 mouse! true false frame-with
snakes @ constant snakes-before
T{ s" 99" choose-right menu-open snakes @ snakes-before - -> 0 100 }T
T{ drop-numbers application-count count-before = s" 3" title? s" Forth" title? s" Snake" title? -> true false true true }T

\ The second menu turns the computer off or restarts it. Pressing the other title goes
\ from one menu to the other.
: press-system on-bar 240 10 240 10 mouse! true false frame-with false true frame-with ;
T{ press-bar press-system menu-open system-menu = menu-open menu-size -> true 2 }T
: choose-system ( row -- ) row-height * bar-height + 5 + 240 swap 2dup mouse! false true frame-with ;
T{ 0 choose-system menu-open job @ ' run-started = started ' reboot = -> 0 true true }T
0 job !
T{ press-system 1 choose-system started ' shutdown = -> true }T
0 job !
T{ press-system press-bar menu-open applications-menu = press-bar menu-open -> true 0 }T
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
