\ Tasks switch by themselves, between words and while waiting. ALONE prevents it.

\ This task counts all the time, and shows by that whether it gets to run.
variable beats
: beat alone 1 beats +! ;
: beating begin beat again ;
' beating start-task constant beater
: sees-beat beats @ begin beats @ over <> until drop ;
T{ sees-beat -> }T
T{ beats @ 5 ms beats @ = -> false }T

\ ALONE prevents that, until the definition ends in whatever way. BEAT needs the same, as a task could count
\ on another processor otherwise (tests/system/visits.fs).
: spend uptime 20 + begin uptime over > until drop ;
: quiet alone beats @ spend beats @ = ;
T{ quiet sees-beat -> true }T
: nested alone beats @ quiet drop spend beats @ = ;
T{ nested sees-beat -> true }T
: quiet-waiting alone beats @ pause 5 ms beats @ = ;
T{ quiet-waiting sees-beat -> true }T
: leaves-early alone true if exit then ;
T{ leaves-early sees-beat -> }T
: fails-alone alone 7 throw ;
T{ ' fails-alone catch sees-beat -> 7 }T
fails-alone
\ expect: error: nothing caught 7
T{ sees-beat -> }T
see fails-alone
\ expect: : fails-alone alone 7 throw ;

\ Files work while another task runs, and in several tasks at once.
: writes s" from a task" s" task-file" write-file ;
T{ ' writes start-task ' writes start-task finish finish s" task-file" read-file 2dup s" from a task" text= -rot free-file -> true }T
delete task-file
beater stop-task

\ A task that is in ALONE most of the time still lets others run in between.
: hogs alone spend ;
: hogs-and-throws alone spend 1 throw ;
: greedy begin hogs ['] hogs-and-throws catch drop again ;
: ten-turns 10 0 do pause loop ;
' greedy start-task constant glutton
T{ uptime ten-turns uptime swap - 3000 < -> true }T
glutton stop-task
