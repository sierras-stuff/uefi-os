\ Loops that all processors run together. Each takes a few of the numbers, runs the word with every one of them,
\ and comes back for more. So nobody has to know before how long each number takes, and a processor that is
\ slower, or has other work, takes fewer.
\
\ In a process, its helpers take part instead (kernel/system/helpers.fs).

256 buffer: loop-space
\ Nothing else is near this number, as all of them write to it (learn/processors.html explains why).
loop-space 128 + constant loop-next      \ the first number that nobody has taken
0 value loop-stop
0 value loop-step                        \ how many to take at once
code take-numbers-of ( address n -- n ) \ adds to a number in one step, and returns what it was
  mov rax, [rbp]
  mov rdx, [rbp + 8]
  lock xadd [rdx], rax
  add rbp, 8
  mov [rbp], rax
  ret
end-code

\ Runs on each of the processors. SUMS? says whether the word returns a number to add up.
: loop-part { xt sums? | first last before sum -- sum }
  begin
    loop-next loop-step take-numbers-of to first  first loop-step + loop-stop min to last
  first last < while
    sp@ to before
    sums? if last first do i xt execute +to sum loop else last first do i xt execute loop then
    sp@ before <> abort" the word of a shared loop leaves too much or too little on the stack"
  repeat sum ;

\ There is one set of the values above. If another task uses it, a loop runs only here.
variable loop-owner                      \ a task, which can have ended without giving it back
: claim-loop ( -- flag )
  alone loop-owner @ dup if task-exists? then if false else this-task loop-owner ! true then ;
: loop-alone { stop start xt sums? | sum -- sum }
  stop start ?do i xt execute sums? if +to sum then loop sum ;

64 1 table: loop-helper                  \ 1 for each processor that takes part
: helps? ( n -- flag ) ['] loop-helper need-entry c@ 0<> ;
: can-help? ( n -- flag ) \ not if it has work from RUN-ON, or results that nobody has taken
  dup running? 0= if drop false exit then
  dup processor processor-memory @  dup memory-word @ if 2drop false exit then  false 2 no-visitor? ;
: ask-helpers { count xt sums? -- } \ no more of them than there are pieces
  processor-total 1 ?do
    count 1 > 0= if leave then
    i can-help? if  xt sums? 2 ['] loop-part i run-on  1  i ['] loop-helper need-entry  c!  -1 +to count then
  loop ;
: collect-sums ( sum -- sum )
  processor-total 1 ?do i helps? if 0 i loop-helper c!  i processor-results + then loop ;
\ After an error or Ctrl-C. Those who still work find no more numbers. A word that does not end is stopped.
: dismiss-helpers ( -- )
  loop-stop loop-next !  uptime 100 + { end }
  processor-total 1 ?do
    i helps? if
      0 i loop-helper c!
      begin i processor-working? uptime end < and while i end wait-for-work repeat
      i processor-working? if i stop-processor else 0 i processor processor-memory @ memory-word ! then
    then
  loop ;

16 constant pieces-each                  \ More are fairer, but every piece takes time, too.
: loop-together { stop start xt sums? | pieces -- sum }
  ['] loop-helper room-of 0 do 0 i loop-helper c! loop
  stop to loop-stop  start loop-next !
  stop start - processor-count pieces-each * / 1 max to loop-step
  stop start - loop-step 1- + loop-step / to pieces
  pieces xt sums? ask-helpers
  xt sums? loop-part collect-sums ;
: run-loop { stop start xt sums? -- sum }
  use-table  xt check-support
  stop start > 0= if 0 exit then
  claim-loop 0= if stop start xt sums? loop-alone exit then
  stop start xt sums? ['] loop-together catch
  dup if dismiss-helpers then  0 loop-owner !  throw ;

: shared-loop ( end start xt -- ) false run-loop drop ;   \ xt: n --
: shared-sum  ( end start xt -- sum ) true run-loop ;     \ xt: n -- n

export shared-loop shared-sum
