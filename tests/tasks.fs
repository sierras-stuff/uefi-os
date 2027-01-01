\ Tasks have their own stacks and state, and end without harming each other.
\ A switch can happen between any two words, so these tests wait for what a task does,
\ and do not count turns. When it happens is tested in switching.fs.

\ TURN writes a letter each time that a task runs, and TURNS? compares them.
create turns 20 allot  variable turn#
: turn ( char -- ) alone turns turn# @ + c! 1 turn# +! ;
: turns? ( text length -- flag ) turns turn# @ text= 0 turn# ! ;

\ The first tasks also make page tables, which stay. After that, and after freeing what
\ earlier files left, each task has to give back all its memory.
: pinger 3 0 do 'a' turn pause loop ;
' pinger start-task ' pinger start-task finish finish  \ This only warms up the page tables.
0 turn# !
wordlist empty end-wordlist forget empty
pages-free constant pages-without

\ Two tasks at once
T{ ' pinger start-task ' pinger start-task 2dup = pages-free pages-without < 2swap finish finish -> false true }T
T{ s" aaaaaa" turns? pages-free pages-without = -> true true }T

\ Stack, BASE, STATE and the source text belong to a task.
variable seen
: own-state depth base @ state @ source nip 16 base ! 1 2 3 pause 2drop drop base @ + + + + seen ! ;
T{ 7 8 ' own-state start-task finish base @ seen @ -> 7 8 10 26 }T

\ CATCH in one task does not end another, nor get its errors.
: thrower 5 throw ;
: slow-thrower pause 6 throw ;
: catcher ['] slow-thrower catch seen ! ;
: catch-both ['] catcher start-task ['] thrower catch swap finish seen @ ;
T{ catch-both -> 5 6 }T

\ An error ends only the task that it happens in. The rest of the line goes on.
: missing-item drop ;
: ending ( xt -- flag ) start-task finish pages-free pages-without = ;
T{ ' missing-item ending -> true }T
\ expect: error: stack underflow
\ expect: the task has ended
: fills-stack begin 1 again ;
T{ ' fills-stack ending -> true }T
\ expect: error: stack overflow
: fills-return recurse 1 ;
T{ ' fills-return ending -> true }T
\ expect: error: return stack overflow
: fills-kernel s" fills-kernel" evaluate ;
T{ ' fills-kernel ending -> true }T
\ expect: error: kernel stack overflow
T{ ' thrower ending -> true }T
\ expect: error: nothing caught 5

\ A task keeps running when the first one makes a mistake.
' pinger start-task constant survivor nonsense9
\ expect: error: nonsense9 is not defined
T{ survivor finish s" aaa" turns? -> true }T

\ Machine code can pause, too.
code pausing call pause call pause ret end-code
: after-code pausing 'c' turn ;
T{ ' after-code start-task finish s" c" turns? -> true }T

\ Stopping tasks: another one, itself, and those that cannot be stopped
: endless-task begin pause again ;
T{ ' endless-task start-task dup pause stop-task task-exists? pages-free pages-without = -> false true }T
: stops-itself this-task stop-task 'x' turn ;
T{ ' stops-itself ending turn# @ -> true 0 }T
T{ this-task first-task = 0 task-exists? -> true false }T
first-task stop-task
\ expect: error: the first task cannot be stopped
5 stop-task
\ expect: error: there is no such task

\ The desktop belongs to the first task.
: shows-nothing ( -- ) ;
: runs-there ( -- ) ['] shows-nothing run-ui ;
T{ ' runs-there start-task finish -> }T
\ expect: error: only the first task can do this; use open-window
