\ The desktop and its Forth window. A task of its own draws them, and hands what is
\ typed in the window to the first task.
variable frames
new
gui

\ From here on, the lines are typed into the text field of the window. It shows the
\ line and what it prints like the text prompt does.
look-inside
6 7 * .
\ expect: 6 7 * . 42  ok
: twice
  2 * ;
\ expect:   2 * ;  ok
21 twice
.
\ expect: . 42  ok
drop
\ expect: error: stack underflow
0 @
\ expect: error: cannot access address $0

\ A window that causes an error is closed, and the others stay.
: counter 1 frames +! ;  ' counter open-window
100 ms
: faulty 1 0 / ;  ' faulty open-window
\ expect: error: divide error
\ expect: That window has been closed.
100 ms
T{ app-count frames @ 0> ' faulty opened? -> 2 true false }T

\ A window goes on when its wordlist is forgotten.
forth wordlist drawings
variable drawn
: drawing 1 drawn +! ;  ' drawing open-window
look-inside
drawings drawn forth forget drawings look-inside
0 over !
100 ms
T{ dup @ 0> app-count -> true 3 }T
drop

\ There is only one desktop.
gui
\ expect: gui The GUI is already running.

\ Commands run in the first task, and the desktop goes on drawing meanwhile.
this-task first-task = ui-task @ desktop-task = . .
\ expect: this-task first-task = ui-task @ desktop-task = . . -1 -1  ok
last-frame 300 ms last-frame <> .
\ expect: last-frame 300 ms last-frame <> . -1  ok

\ A command gets the keys, and what it does not read is the next line.
key emit cr
Q6 8 * .
\ expect: key emit cr Q
\ expect: 6 8 * . 48  ok

\ Tab completes the name before the cursor, with the capitals of its definition, and adds a space.
: Tabbed-Word 42 ;
tabbed-	. 5 .
\ expect: Tabbed-Word . 5 . 42 5  ok
\ COMPLETED does the same in a field of its own, with the cursor N characters before the end. It leaves the text, the
\ position of the cursor, and whether names were listed.
100 field: own-field
: completed ( text length n -- text length cursor listed? )
  alone >r own-field set-field r> negate field-cursor +! complete-name >r own-field field-text field-cursor @ r> ;
T{ s" 1 tabbed-w" 0 completed 2swap s" 1 Tabbed-Word " text= -> 14 false true }T
\ A space that is there already is not added again.
T{ s" tabbed-w 2" 2 completed 2swap s" Tabbed-Word 2" text= -> 12 false true }T
T{ s" 1 no-such-name" 0 completed 2swap nip -> 14 false 14 }T
T{ s" 1 " 0 completed 2swap nip -> 2 false 2 }T
\ If several names are possible, only what they have in common is added. The next Tab lists them.
: tabbed-worth 43 ;
T{ s" tabb" 0 completed 2swap s" tabbed-wor" text= -> 10 false true }T
T{ s" tabbed-wor" 0 completed 2swap nip -> 10 true 10 }T
\ expect: T{ s" tabbed-wor" 0 completed 2swap nip -> 10 true 10 }T tabbed-worth Tabbed-Word
\ A name that is defined twice counts once.
: once-more 1 ;
: once-more 2 ;
T{ s" once-m" 0 completed 2swap s" once-more " text= -> 10 false true }T
\ Many names are not all listed.
T{ s" c" 0 completed 2swap nip shown max-shown > -> 1 true 1 true }T
\ Only the lists that are available to the line count.
wordlist tab-list
: hidden-tab 1 ;
T{ s" hidden-t" 0 completed 2swap nip -> 11 false 11 }T
end-wordlist
T{ s" hidden-t" 0 completed 2swap nip -> 8 false 8 }T

\ An error clears the stack.
1 2 nonsense10
\ expect: error: nonsense10 is not defined
5 throw
\ expect: error: nothing caught 5
depth .
\ expect: depth . 0  ok

\ A command can borrow the screen, and the desktop gets it back in any case. These
\ return the key that they may have got, which belongs to the next line.
: return-key ui-key ?dup if pass-key then ;
: brief return-key close-ui ;
' brief run-ui ui-task @ desktop-task = 2 .r
\ expect: ' brief run-ui ui-task @ desktop-task = 2 .r -1 ok
: breaks return-key 6 throw ;
' breaks run-ui
\ expect: error: nothing caught 6
ui-task @ desktop-task = 3 .r
\ expect: ui-task @ desktop-task = 3 .r  -1 ok

\ If its task ends, another one draws the desktop.
desktop-task stop-task
300 ms desktop-alive? .
\ expect: 300 ms desktop-alive? . -1  ok

\ What is defined in the window can be saved like at the prompt.
new
: from-window 77 ;
save window-file
look-inside
T{ program-changed? -> false }T

\ CONSOLE goes back to the text prompt. The stack is empty there but for what this
\ test puts on it.
console
T{ canvas? ui-running depth start @ - -> false false 2 }T
delete window-file

\ CONSOLE leaves the desktop. Leaving an interface does not.
gui
close-ui
T{ in-desktop @ canvas? ui-running -> true true true }T
console
T{ in-desktop @ canvas? -> 0 false }T
