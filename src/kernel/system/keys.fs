\ Typed keys and lines. Only one task gets the keys: the one with the interface, which can
\ pass them on, or else the one that runs commands.

\ Keys that the task with the interface has passed on

256 constant passed-size
passed-size buffer: passed
variable passed-in  variable passed-out  \ count up forever
0 passed-in !  0 passed-out !
: passed-count ( -- n ) passed-in @ passed-out @ - ;
: passed-room  ( -- n ) passed-size passed-count - ;
: passed-place ( n -- address ) passed-size mod passed + ;

: pass-key ( char -- )
  alone passed-count passed-size < if
    passed-in @ passed-place c!  1 passed-in +!
  else drop then ;
: passed-key ( -- char | 0 ) \ takes back one that was not read
  alone passed-count if passed-out @ passed-place c@  1 passed-out +! else 0 then ;

: key? ( -- flag )
  alone this-task ui-task @ = if
    \ Keys that cannot be passed on have to wait, or they would be lost.
    typed? passed-count passed-size < and exit
  then
  this-task key-task @ =
  passed-count 0<>  ui-task @ 0= typed? and or and ;

\ If Ctrl-C came first, it has to stop this task before the key is taken, as that belongs to the
\ next reader. A Ctrl-C for another task is no reason to wait.
: key ( -- char )
  begin key? 0= while wait-turn repeat
  alone check-stop
  this-task ui-task @ <> passed-count 0<> and if passed-key else take-typed then ;

10 constant key-return  8 constant key-erase

\ Reads a line and shows it. The line can be corrected with Backspace.
: accept { address size | length typed -- length }
  begin
    true show-cursor  key to typed  false show-cursor
    typed key-return <>
  while
    typed key-erase = if
      length if -1 +to length erase-char then
    else
      typed 9 = if bl to typed then
      length size <  typed printable? and if
        typed emit  typed address length + c!  1 +to length
      then
    then
  repeat space length ;

forth-list move-words key? key accept
export pass-key passed-key passed-room
