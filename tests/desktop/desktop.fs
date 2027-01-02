\ The desktop and its Forth window. A task of its own draws them, and hands what is
\ typed in the window to the first task.
variable frames  shared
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

\ The arrow keys bring earlier lines back, also after the window was closed, as the kernel has the lines. Ctrl-P is the
\ code of the key Up.
variable recalled  0 recalled !
1 recalled +!
\ press: ctrl-p

T{ recalled @ -> 2 }T
1 recalled +!
prompt-program last-window close-window show-forth
\ press: ctrl-p
\ press: ctrl-p

T{ recalled @ -> 4 }T
\ Tab completes the word before the cursor.
: Tabbed-Word 42 ;
tabbed-	.
\ expect: Tabbed-Word . 42  ok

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
: counted ( address -- n ) newest-app own-host host-process @ get-value ;
T{ 100 ms dup counted 300 ms over counted over - 0> nip app-count -> true 3 }T
drop

\ There is only one desktop.
gui
\ expect: gui The GUI is already running.

\ Commands run in the first task, and the desktop goes on drawing meanwhile.
this-task first-task = ui-task @ desktop-task = . .
\ expect: this-task first-task = ui-task @ desktop-task = . . -1 -1  ok
last-frame 300 ms last-frame <> .
\ expect: last-frame 300 ms last-frame <> . -1  ok

\ They also go on during a frame, here one that takes long in the process of the desktop.
gui-words internals desktop-words internals
variable pauses  0 pauses !
: spend ( ms -- ) uptime + begin uptime over > until drop ;
: slow-desktop ( -- ) pauses @ 1 = if 400 spend then  1 pauses +!  desktop-frame ;
: longest-gap ( ms -- n ) uptime dup rot + 0 { last end gap } begin uptime last - gap max to gap  uptime dup to last  end > until gap ;
frame-word constant usual-frame  ' slow-desktop to frame-word
' end-desktop-process between-frames
T{ 300 ms 0 pauses desktop-process send-value 600 longest-gap 100 < pauses desktop-process get-value 1 > -> true true }T
\ A command that closes a window waits for the end of the frame.
: closes-late ( -- flag ) 1 pauses desktop-process send-value  150 ms  frame-process 0<>  uptime ['] counter close-window uptime swap - 100 > and ;
T{ closes-late ' counter opened? frames-stopped -> true false false }T
' counter open-window  usual-frame to frame-word
' end-desktop-process between-frames

\ A command gets the keys, and what it does not read is the next line.
key emit cr
Q6 8 * .
\ expect: key emit cr Q
\ expect: 6 8 * . 48  ok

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
