\ What processes and processors have used, the Task Manager, which shows that, and ending a process by its number.
new
include applications/system/task-manager/usage.fs
include applications/system/task-manager/window.fs
default-words
look-inside system-words internals driver-words internals ui-words internals gui-words internals task-manager-words internals

\ The time of a process counts while a processor runs it, here the first one, and not while it waits.
: busy-for ( ms -- ) uptime + begin uptime over > until drop ;
process constant worker
: used-ms ( process -- n ) cycles swap process-used so-far  cycles first-cycles - uptime first-uptime - / / ;
T{ worker used-ms 20 < -> true }T
T{ 200 1 0 ' busy-for worker in-process  worker used-ms 150 1500 within -> true }T
T{ worker process-used @ 100 ms worker process-used @ = -> true }T
\ The same on any processor, also before the word has ended
worker used-ms value used-then
1000000 1 0 ' busy-for worker start-in-process
: run-for ( ms -- ) uptime + begin schedule-here 1 ms uptime over > until drop ;
T{ 200 run-for  worker process-finished @  worker used-ms used-then - 20 > -> 0 true }T

\ Memory: the pages that would be free without the process
worker stop-run
worker own-pages value pages-then
T{ pages-then 100 >  32 worker process-pages 0<>  worker own-pages pages-then - 32 40 within -> true true true }T

\ Names, and what kind of process it is
: named? ( process name length kind -- flag ) { process name length kind } process process-name kind = -rot name length text= and ;
T{ clock-driver server-process @ s" clock" driver-kind named? -> true }T
T{ file-server server-process @ s" run-file-server" server-kind named? -> true }T
T{ worker s" " other-kind named? -> true }T
T{ s" some/folder/clock.app" file-title s" clock" text= -> true }T

\ The list has all processors and processes. The first row of the table is the kernel, and there are no shares before the second list.
T{ system-usage 2dup nip usage-bytes = -rot over usage-processors @ processor-total = -rot over usage-processes @ process-count = -rot free-file -> true true true }T
: row-of ( process -- row ) process-number @ row-count 0 ?do i nth-row row-number @ over = if drop i nth-row unloop exit then loop drop 0 ;
update-rows
T{ row-count process-count 1+ =  0 nth-row row-name count s" kernel" text=  worker row-of row-share @ -> true true 0 }T
1000000 1 0 ' busy-for worker start-in-process
50 run-for update-rows 300 run-for update-rows
T{ worker row-of row-share @ 100 1001 within  worker row-of row-processor @ 0 processor-total within -> true true }T
T{ clock-driver server-process @ row-of row-name count s" driver clock" text= -> true }T

\ The orders. The names are in the order of the alphabet, and the largest numbers come first.
: in-order? ( -- flag ) row-count 1 ?do i nth-sorted i 1- nth-sorted comes-before? if false unloop exit then loop true ;
: sorted-by? ( order -- flag ) to row-order sort-rows in-order? ;
T{ by-name sorted-by? by-processor sorted-by? by-time sorted-by? by-memory sorted-by? by-share sorted-by? -> true true true true true }T
T{ by-memory to row-order sort-rows  row-count 1- nth-sorted row-number @ -> 0 }T
by-share to row-order

\ How numbers look
T{ 1000 share-text s" 100.0%" text= 7 share-text s" 0.7%" text= -> true true }T
T{ 256 memory-text s" 1.0 MiB" text= -1 memory-text nip -> true 0 }T
T{ usage usage-rate @ 999 * time-text s" 999 ms" text=  usage usage-rate @ 12340 * time-text s" 12.3 s" text= -> true true }T

\ The window. The chosen process stays chosen when its row moves. The process must not
\ begin with lists of the kernel.
: forget-usage ( -- ) usage usage-length free-file  usage-past past-length free-file  0 to usage 0 to usage-past ;
forget-usage
true canvas
' draw-tasks new-app
begin-hosts ' draw-tasks find-host show-host
' draw-tasks find-host host-process @ wait-for-process  begin-hosts
T{ ' draw-tasks find-host host-length @ 2000 > -> true }T
worker process-number @ to chosen-number
T{ by-name to row-order sort-rows choose-row chosen-row row-number @ worker process-number @ = -> true }T
T{ can-end? 0 to chosen-number choose-row chosen-row can-end? -> false 0 0 }T
' draw-tasks end-own
false canvas
0 to frame-at                            \ The window has asked for its next frame.
worker stop-run  worker end-process

\ Only what the user has started can be ended.
clock-driver server-process @ process-number @ end-numbered
\ expect: error: only windows, jobs and commands can be ended
123456789 end-numbered
\ expect: error: there is no such process

\ A job
: endless ( -- ) begin again ;
meanwhile endless
T{ 0 nth-job job-process @ dup process-name job-kind = -rot s" job 1: endless" text= rot process-number @ end-numbered end-wanted job-total -> true true 0 }T
\ A window. Without a word for signals, it closes at once.
: small-window ( -- ) ;
' small-window open-window
T{ ' small-window window-process dup s" small-window" window-kind named? swap process-number @ end-numbered end-wanted ' small-window opened? -> true false }T
\ A command stops as with Ctrl-C.
: end-command-soon ( -- ) 100 ms  key-reader process-number @ end-numbered end-wanted ;
' end-command-soon start-task drop  safely endless
\ expect: stopped
T{ key-reader process-to-end -> 0 0 }T

\ The command PROCESSES shows the same table.
processes
\ expect: CPU       time     memory  name
