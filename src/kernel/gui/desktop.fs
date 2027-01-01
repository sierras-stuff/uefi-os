\ The task of the desktop, and the commands that start and end it. The desktop draws itself in a process
\ (desktop-process.fs). The task starts that, and goes on with what only the kernel can do for it.

\ Without a focus, a key would get lost. A command may be about to open a window, and the Forth window takes the
\ focus in its next frame.
: prompt-draws? ( -- flag )
  prompt-program dup if last-window then  dup if own-host then { host }
  host if host host-started @  host unresponsive? 0= and else false then ;
: must-wait? ( -- flag ) focus if keys-wait? else keys-wait? busy? or prompt-draws? or then ;

' must-wait? to keys-held-word

\ It ends after CONSOLE, or if it fails.
0 value desktop-task
0 value desktop-word                     \ one turn of its work (desktop-process.fs)
0 value end-desktop-word                 \ ends the process
: desktop-alive? ( -- flag ) desktop-task dup if task-exists? then ;
\ Only while it has the screen, or it would undo the CLOSE-UI of a command.
: keep-running ( -- )
  alone ui-task @ this-task = if true to ui-running then ;
: desktop-loop ( -- )
  forth                                  \ so that any other list can be forgotten
  finish-frames                          \ of the last time
  begin in-desktop @ while keep-running desktop-word execute repeat
  0 to frames-from  begin frame-process while desktop-word execute repeat ;
: desktop-main ( -- ) ['] desktop-loop catch drop  ['] finish-frames catch drop
  end-desktop-word ?dup if catch drop then  0 to desktop-task ;

\ After Ctrl-C. If the process has been busy with one frame for a while, it hangs, and the task starts another one.
500 constant hung-ms
: drop-hung-desktop ( -- )
  alone  frame-process 0<>  desktop-alive? and  ui-task @ desktop-task = and  uptime last-frame - hung-ms > and
  if end-desktop-word execute then ;

\ Starts it if it is not there. If it could not draw even once, only the text prompt
\ is left.
: keep-desktop ( -- )
  alone desktop-alive? if exit then
  frames-work if
    false to frames-work  ['] desktop-main start-task to desktop-task
  else
    false in-desktop !  ." The desktop does not work." cr
  then ;

\ A command may have had the screen, and may have ended with an error, or after CLOSE-UI.
: return-screen ( -- )
  alone  false to frames-stopped
  desktop-alive? if desktop-task ui-task !  in-desktop @ to ui-running  2 to frames-due then ;

: run-job ( -- )
  job @ catch dup if
    \ Errors of the system have been reported when they happened.
    dup -28 = if drop-hung-desktop then
    dup -1 = over -28 = or 0= if cr ." error: nothing caught " dup 0 .r cr then
    clear-stack 0
  then drop
  return-screen
  \ While the desktop ends, it must not take keys that are for the text prompt.
  in-desktop @ if 0 job ! then ;

\ Shows the desktop and runs what is entered there, until CONSOLE. After an error
\ that nothing caught, or Ctrl-C while nothing runs, forth.c calls this again.
: run-desktop ( -- )
  definition-changes @ >r
  process-has-screen true capture  0 job !  drop-hung-desktop
  begin keep-desktop in-desktop @ while
    return-screen
    begin job @ 0= desktop-alive? and in-desktop @ and while 1 ms repeat
    job @ if run-job then
  repeat
  begin desktop-alive? while pause repeat
  0 takes-ctrl-c !  0 job !  no-window
  false capture false canvas page
  ." Type gui to return to the desktop." cr
  \ The commands have been added to the program already, and GUI defined nothing.
  r> definition-changes ! ;

\ While the file STARTUP runs, GUI and EDIT only prepare the windows.
true value starting
: enter-desktop ( -- )
  starting if exit then
  check-screen
  graphics-driver 0= abort" there is no screen with a driver"
  prompt-program 0= abort" no application has a window for commands"
  true in-desktop !  true to frames-work  run-desktop ;

: gui ( -- )
  in-desktop @ if ." The GUI is already running." cr exit then
  starting 0= if show-forth then enter-desktop ;

: start-desktop ( -- )
  false to starting
  graphics-driver 0=  prompt-program 0= or if exit then
  show-forth-behind
  enter-desktop ;

\ Leaves the desktop for a text prompt on the whole screen.
: console ( -- ) false in-desktop ! close-ui ;

export opens-with open-window window-app command-app process-app drop-app
export gui console run-desktop start-desktop
