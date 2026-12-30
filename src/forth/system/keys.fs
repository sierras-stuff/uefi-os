\ Typed keys and lines. Only one task gets the keys: the one with the interface, which can
\ pass them on, or else the one that runs commands.

\ Keys that the task with the interface has passed on

256 constant passed-size
passed-size buffer: passed
variable passed-in  variable passed-out  \ count up forever
0 passed-in !  0 passed-out !
: passed-count ( -- n ) passed-in @ passed-out @ - ;
: passed-place ( n -- address ) passed-size mod passed + ;

: pass-key ( char -- )
  alone passed-count passed-size < if
    passed-in @ passed-place c!  1 passed-in +!
  else drop then ;
: passed-key ( -- char | 0 ) \ takes back one that nobody has read
  alone passed-count if passed-out @ passed-place c@  1 passed-out +! else 0 then ;

: key? ( -- flag )
  alone this-task ui-task @ = if
    \ Keys that cannot be passed on have to wait, or they would be lost.
    typed? passed-count passed-size < and exit
  then
  this-task key-task @ =
  passed-count 0<>  ui-task @ 0= typed? and or and ;

\ If Ctrl-C came first, it has to stop us before we take the key, which is for whoever
\ reads next. If it is for another task, it is no reason to wait.
: key ( -- char )
  begin key? 0= while wait-turn repeat
  alone check-stop
  this-task ui-task @ <> passed-count 0<> and if passed-key else take-typed then ;

10 constant key-return  8 constant key-erase

\ Reads a line and shows it. The line can be corrected with Backspace.
: accept ( address size -- length )
  >r 0                                   \ address length
  begin
    true show-cursor key false show-cursor
    dup key-return <>
  while
    dup key-erase = if drop  dup if 1- erase-char then else
      dup 9 = if drop bl then
      over r@ <  over printable? and if
        dup emit  2 pick 2 pick + c!  1+
      else drop then
    then
  repeat r> 2drop nip space ;

public pass-key passed-key key? key accept
