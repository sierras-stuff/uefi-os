\ Commands that are entered on the desktop, usually in the window of an application for that (applications/programming/forth).
\ They run in the first task, as at the text prompt. The lines are kept here, so that they outlast the window.

200 constant max-line
16 max-line cell+ table: history-entry  stays-in-kernel   \ the length, and the line
0 value history-count                    \ lines entered so far

: history-line ( n -- text length ) history-entry dup cell+ swap @ ;
: remember ( text length -- )
  history-count ['] history-entry need-entry 2dup ! cell+ swap move  1 +to history-count ;

: clear-stack ( ... -- ) begin depth while drop repeat ;

\ Runs the last line as the text prompt would. The text must stay in place,
\ because strings in it are used where they are.
: run-command ( -- )
  history-count 1- history-line
  2dup type space interpret-line
  state @ if ."  compiled" else ."  ok" then cr ;

\ Does the same as typing the line would.
: enter-line ( text length -- ) remember  ['] run-command job ! ;

\ The window for commands. An application file with the line "job: prompt" says that its application has it.
0 value prompt-program                   \ or 0
: show-forth ( -- ) prompt-program ?dup if show-program then ;
: show-forth-behind ( -- ) \ what was opened before stays in front
  newest-app focus { front keys }  show-forth  front if front show-window  keys to focus then ;
' show-forth to show-forth-word

23 constant key-switch                   \ Ctrl-W, which is never for a command
