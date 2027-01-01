\ Ctrl-C stops a command that does not end by itself, and nothing else.
\ The lines with a colon tell run-tests.py to do something: "until" waits for a line of
\ output, "wait" for some seconds, and "press" types a key without a new line.

\ An endless loop in Forth. The interpreter checks for Ctrl-C between two words.
: spin begin again ;
cr ." ready" cr
\ until: ready
spin
\ wait: 0.5
\ press: ctrl-c
\ until: stopped
cr ." still alive" cr
\ until: still alive

\ UNDISTURBED makes Ctrl-C wait until a word is done, as FORGET needs it, but not longer.
\ An error in such a word must not leave it that way, or all tests below would hang.
variable reached  0 reached !
: spend ( ms -- ) uptime + begin uptime over > until drop ;
: holds undisturbed 900 spend 1 reached ! ;
: holds-then-goes-on holds 900 spend 2 reached ! ;
holds-then-goes-on
\ wait: 0.4
\ press: ctrl-c
cr ." held for a while" cr
\ until: held for a while
T{ reached @ -> 1 }T
: fails-inside undisturbed 5 throw ;
T{ ' fails-inside catch -> 5 }T

\ One in machine code never gets back to the interpreter, so an interrupt has to
\ stop it.
code hang .x: jmp .x end-code
: hang2 hang ;
code hang3 call hang2 ret end-code
hang3
\ wait: 0.5
\ press: ctrl-c
cr ." out of the code" cr
\ until: out of the code

\ Ctrl-C is meant for the first task. A task that does not let it run is stopped, too.
: hog alone begin again ;
' hog start-task drop pause
\ wait: 0.5
\ press: ctrl-c
cr ." the hog has gone" cr
\ until: the hog has gone

\ A task in the background goes on. This one stays busy during all tests below.
' spin start-task constant spinner
spin
\ wait: 0.5
\ press: ctrl-c
cr ." back from the loop" cr
\ until: back from the loop
T{ spinner task-exists? -> true }T

\ In the desktop, Ctrl-C stops a command in the Forth window, but not the desktop.
gui
cr ." the desktop answers" cr
\ until: the desktop answers
spin
\ wait: 0.5
\ press: ctrl-c
cr ." the window answers" cr
\ until: the window answers
\ wait: 1

\ A window can wait in KEY, and Ctrl-C must not close it even if it comes between KEY?
\ and KEY. This window always gives it the time for that: it sees the x within 200 ms,
\ and takes it 300 ms later. It does so only once, to leave the other keys
\ alone. The x goes on to the command line, where the backspace deletes it.
variable drawn  variable waiting  true waiting !
: slow-window
  1 drawn +!
  waiting @ if 200 ms key? if false waiting ! 300 ms key pass-key then then ;
' slow-window open-window
\ wait: 0.5
\ press: x
\ wait: 0.25
\ press: ctrl-c
\ wait: 1
\ press: backspace
T{ drawn @ 600 ms drawn @ <> -> true }T
cr ." it still draws" cr
\ until: it still draws

\ With nothing to stop, the desktop stays as well.
\ press: escape
\ press: ctrl-c
\ wait: 0.5
T{ canvas? -> true }T
spinner stop-task

\ In the editor, Ctrl-C copies and does not disturb the prompt, so the 7 stays on its
\ stack. The editor gets what is typed after EDIT, and Ctrl-W goes to the Forth window
\ and back.
look-inside
: current ( -- window ) s" Editor" check-application entry-word @ last-window ;
: from-start ( -- text length ) s" editor-words internals 0 to ed-mark" ;  \ selects from the start of the text
7
edit some-text
\ wait: 0.5
copied text
\ press: ctrl-w
\ wait: 0.5
from-start current window-process mail 2 0 ' evaluate current window-process in-process
\ press: ctrl-w
\ wait: 0.5
\ press: ctrl-c
\ wait: 0.5
\ press: ctrl-w
\ wait: 0.5
T{ dup clip-length -> 7 12 }T
discard

\ While the text runs, Ctrl-C stops it.
\ press: ctrl-w
\ wait: 0.5
spin
\ press: ctrl-r
\ until: running some-text
\ wait: 0.5
\ press: ctrl-c
\ wait: 0.5
\ press: ctrl-w
\ wait: 0.5
cr ." the text has stopped" cr
\ until: the text has stopped
discard

\ A window that copies with Ctrl-C can hang, and then the key is never read. So the
\ next Ctrl-C stops the window. It hangs only in its fifth frame, when it is known
\ that it copies.
variable frame-count  0 frame-count !
: hanging
  true to copies  1 frame-count +!
  frame-count @ 5 > if begin again then ;
' hanging open-window
\ wait: 1.5
\ press: ctrl-c
\ wait: 1
\ press: ctrl-c
\ until: That window has been closed.
cr ." the others go on" cr
\ until: the others go on
T{ ' hanging opened? -> false }T
console
