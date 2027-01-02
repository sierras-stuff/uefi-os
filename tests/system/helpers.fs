\ Helpers: other processors that run words for a process, in its memory. The words are the same as in the kernel.
\ With a single processor there are none, so this file needs several.
new
look-inside system-words internals driver-words internals
first-process @ constant before
: square ( n -- n ) dup * ;
: sum-squares ( n -- sum ) 0 ['] square shared-sum ;

\ A shared loop changes the memory of the process, and that of the kernel stays as it is.
create numbers-there 1000 cells allot  numbers-there 1000 cells erase
: put-one ( n -- ) dup 7 * swap cells numbers-there + ! ;
: add-up ( -- n ) 0 1000 0 do i cells numbers-there + @ + loop ;
: fill-all ( -- n ) 1000 0 ['] put-one shared-loop  add-up ;

\ Each number is taken once, and every helper gets some if the loop is long enough.
create who 64 cells allot
: note-who ( n -- ) drop  0 40000 0 do i + loop drop  sp@ 16 rshift 63 and cells who + 1 swap +! ;
: count-who ( -- n total ) 400 0 ['] note-who shared-loop  0 0 64 0 do i cells who + @ dup if rot 1+ -rot then + loop ;

\ Errors of a helper are thrown in the process, which can go on afterwards. The loop has numbers left for all.
: bad-numbers ( n -- ) 100 > abort" that number is too large" ;
: use-bad ( -- ) 100000 0 ['] bad-numbers shared-loop ;
: wild ( n -- ) drop 16 @ drop ;
: use-wild ( -- ) 0 ['] wild 1 swap 1 run-on  1 processor-results ;
: empty ( n -- ) drop drop drop ;
: throws ( n -- ) 77 throw ;
: use-throws ( -- code ) 1 ['] throws 1 swap 1 run-on  1 ['] processor-results catch nip ;
: deep ( n -- ) begin dup again ;
: use-deep ( -- ) 1 ['] deep 1 swap 1 run-on  1 processor-results ;
: prints ( n -- ) ." no" drop ;
: use-prints ( -- ) 10 0 ['] prints shared-loop ;
\ A word that nothing checks before: the helper refuses the service itself.
: use-hidden ( -- ) ['] cr ['] execute 1 swap 1 run-on  1 processor-results ;

\ One that does not end can be stopped, and then has other work.
: stuck ( -- ) begin again ;
: use-stuck ( -- n ) ['] stuck 0 swap 1 run-on  20 ms  1 processor-working?  1 stop-processor
  5 ['] square 1 swap 1 run-on  1 processor-results swap if exit then drop 0 ;
\ If the process has an error while they work, the others stop as well.
0 value own-stack
: one-fails ( n -- ) drop  sp@ own-stack - abs 4096 < abort" the process has failed" begin again ;
: use-one-fails ( -- ) sp@ to own-stack  100 0 ['] one-fails shared-loop ;

\ Memory from PAGES is there for all of them, and can be freed right after a loop.
0 value given
: into-pages ( n -- ) dup cells given + ! ;
: use-pages ( -- flag )
  true 50 0 do 4 pages to given  2048 0 ['] into-pages shared-loop  2047 cells given + @ 2047 = and  given 4 free-pages loop ;

: wake-many ( -- ) 500 wake-processor ;
: destroy ( -- ) processor-count drop  1 processor processor-memory @ 104 $ff fill  1 wake-processor  5 uptime + 1 swap wait-for-work ;
: leave-stuck ( -- ) ['] stuck 0 swap 1 run-on ;

process constant user
T{ 0 1 ' processor-count user in-process -> processor-count }T
T{ 1 user helper process-owner @ processor-count user helper processor-count 1- user helper 0<> -> user 0 true }T
T{ 1000 1 1 ' sum-squares user in-process 0 1 1 ' sum-squares user in-process -> 332833500 0 }T
T{ 0 1 ' fill-all user in-process add-up -> 3496500 0 }T
T{ 0 2 ' count-who user in-process swap 1 > -> 400 true }T
\ The same if the process was started, and other work goes on here.
T{ 1000 1 1 ' sum-squares user start-in-process  1000 sum-squares  user wait-for-process user finish-process = -> true }T

0 0 ' use-bad user in-process
\ expect some error
0 0 ' use-wild user in-process
\ expect: error: page fault on another processor
T{ 0 1 ' use-throws user in-process -> 77 }T
0 0 ' use-deep user in-process
\ expect: error: stack overflow on another processor
0 0 ' use-prints user in-process
\ expect some error
0 0 ' use-hidden user in-process
\ expect: error: cr only works on the first processor
T{ 0 1 ' use-stuck user in-process -> 25 }T
0 0 ' use-one-fails user in-process
\ expect: error: the process has failed
T{ 1000 1 1 ' sum-squares user in-process -> 332833500 }T
T{ 0 1 ' use-pages user in-process -> true }T

\ A helper is no process to run words in, and nobody can start one that does not exist.
0 0 ' stuck 1 user helper in-process
\ expect: error: a helper only works for its process
1 user helper new-helper
\ expect: error: a helper cannot have helpers
user (end-process)
\ expect: error: the process has helpers
0 0 ' wake-many user in-process
\ expect: error: there is no such helper

\ A process that destroys the memory of its helpers only harms itself.
T{ 0 0 ' destroy user in-process  10 1 1 ' square user in-process -> 100 }T
\ They end with their process, also in the middle of work.
user end-process
process constant user
0 0 ' leave-stuck user in-process  10 ms schedule
user end-process
T{ first-process @ before = -> true }T
: all-free? ( -- flag ) true processor-total 1 ?do i free-processor? and loop ;
T{ all-free? -> true }T
