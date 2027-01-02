\ Interfaces of commands on the whole screen, which RUN-UI draws in a process (src/kernel/ui/frames.fs). A frame can take the
\ beginning of the next line, so RETURN-KEY gives that back. AT reads the screen.
new
look-inside system-words internals driver-words internals
first-process @ constant before  drawing-process constant usual-process
: at ( x y -- n ) screen-scale * screen-stride *  swap screen-scale * + 4 * screen + l@ ;
: processes-left ( -- flag ) first-process @ before = ;
: return-key ( -- ) ui-key ?dup if pass-key then ;

\ The word runs in a process with a canvas of its own, and its frames go to the screen. Variables are copies unless they are shared.
variable seen  shared  variable own  0 seen !  0 own !
: three-frames ( -- ) return-key $00ff00 300 300 10 10 box  1 seen +!  1 own +!  own @ 3 = if close-ui then ;
T{ ' three-frames run-ui seen @ own @ -> 3 0 }T
T{ canvas? ui-running ui-task @ drawing-process usual-process = processes-left -> false false 0 true true }T

\ The screen shows each frame when it is complete. The second one comes at least 100 ms later, without any input.
variable frame-times 2 cells allot  shared
: notes-time ( -- ) $00ff00 300 300 10 10 box  own @ 3 < if uptime frame-times own @ cells + ! then  1 own +!  own @ 4 = if close-ui then ;
\ wait: 0.2
T{ ' notes-time run-ui frame-times 2 cells + @ frame-times @ - 50 > -> true }T
\ wait: 0.8

\ Keys, which reach the word with a frame. Esc closes every interface.
variable last-key  shared
: takes-key ( -- ) ui-key [char] q = if ui-key last-key ! close-ui then ;
\ wait: 0.2
' takes-key run-ui
\ wait: 0.3
\ press: q
\ wait: 0.3
T{ last-key @ -> char q }T
: idle ( -- ) ui-key last-key @ max last-key ! ;  0 last-key !
\ wait: 0.2
' idle run-ui
\ wait: 0.3
\ press: escape
\ wait: 0.3
T{ last-key @ ui-running -> key-escape false }T

\ Windows work there as well, and the x of one closes the interface.
200 200 300 200 window: only-frame
: one-window ( -- ) return-key s" Only" only-frame window  true to closed ;
T{ ' one-window run-ui closed ui-running -> false false }T

\ An error ends the process and gives the screen back. What was shared until then has reached the kernel.
: fails-later ( -- ) return-key 1 seen +!  seen @ 12 = if 1 0 / drop then ;
T{ 10 seen ! ' fails-later ' run-ui catch nip seen @ -> -1 12 }T
\ expect: error: divide error
T{ canvas? ui-running ui-task @ drawing-process usual-process = processes-left -> false false 0 true true }T

\ A process has no screen to lend, and another task has to open a window.
: runs-another ( -- ) return-key ['] three-frames run-ui ;
' runs-another run-ui
\ expect: error: only a command can do this; use open-window
: elsewhere ( -- ) ['] three-frames run-ui ;
T{ ' elsewhere start-task finish -> }T
\ expect: error: only the first task can do this; use open-window
T{ canvas? processes-left -> false true }T

\ On the desktop, the interface of a command has the screen until it ends, and the windows are still there afterwards.
variable ticks  shared  0 ticks !
: ticking ( -- ) 1 ticks +! ;
' ticking open-window
gui
look-inside system-words internals driver-words internals
300 ms ' three-frames run-ui 300 ms ticks @ 0> ' ticking opened? and .
\ expect: 300 ms ' three-frames run-ui 300 ms ticks @ 0> ' ticking opened? and . -1  ok
\ Ctrl-C stops one that hangs.
: hangs ( -- ) return-key begin again ;
cr ." it hangs now" cr ' hangs run-ui
\ until: it hangs now
\ wait: 1
\ press: ctrl-c
\ wait: 0.5
look-inside system-words internals driver-words internals
T{ ui-task @ desktop-task = ' ticking opened? -> true true }T
T{ ticks @ 500 ms ticks @ < -> true }T
console
' ticking close-window
T{ processes-left -> true }T
new
