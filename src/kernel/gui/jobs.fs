\ Jobs: lines that run while the prompt accepts others. Each has a process of its own, so any processor can run it, and
\ nothing needs a lock. What a job defines or changes is gone at its end, but not the files that it writes.
\
\ Without a desktop, nothing calls SCHEDULE while the prompt waits for a line. So a task does that, as long as
\ there are jobs. It also says when one has ended.

structure
  cell: job-process                      \ or 0 if the entry is free
  cell: job-since                        \ when it started, in milliseconds
  cell: job-text  cell: job-length
end-structure job-size
8 job-size table: nth-job  stays-in-kernel
0 value job-task                         \ or 0 without jobs

: check-jobs ( -- ) user-mode c@ abort" a process cannot use jobs" ;
: job-runs? ( n -- flag ) nth-job job-process @ 0<> ;
: job-total ( -- n ) 0 ['] nth-job room-of 0 do i job-runs? if 1+ then loop ;
: free-job ( -- n )
  ['] nth-job room-of 0 do i job-runs? 0= if i unloop exit then loop
  ['] nth-job room-of  dup ['] nth-job need-entry drop ;
: .job ( n -- ) ." job " 1+ 0 .r ;
: .job-line ( n -- ) nth-job dup job-text @ swap job-length @ type ;

: remove-job ( n -- )
  alone { n | job process }
  n nth-job to job  job job-process @ to process
  0 job job-process !  process end-process  job job-text @ job job-length @ free-file ;
\ What is printed here can come in the middle of other output.
: to-new-line ( -- ) ui-task @ if 0 transcript nip 0= if exit then then cr ;
: finish-job ( n -- )
  alone { n | thrown }
  n nth-job job-process @ ['] finish-process catch dup if nip then to thrown
  to-new-line n .job  thrown if ."  has failed: " else ."  is done: " then  n .job-line cr
  n remove-job ;
: finish-ended ( -- )
  alone ['] nth-job room-of 0 do
    i job-runs? if i nth-job job-process @ process-finished @ if i finish-job then then
  loop ;
: more-jobs? ( -- flag ) alone job-total 0<>  dup 0= if 0 to job-task then ;
: watch-jobs ( -- ) begin more-jobs? while schedule-here finish-ended wait-turn repeat ;

: evaluate-job ( text length -- ) \ in the process
  evaluate  state @ abort" the line ends in the middle of a definition" ;
: start-job ( text length -- )
  alone { text length | n job new }
  free-job to n  n nth-job to job
  process to new  text length keep-text job job-length ! job job-text !
  uptime job job-since !  new job job-process !
  text length new mail  2 0 ['] evaluate-job new start-in-process
  n .job ."  has started" cr
  job-task 0= if ['] watch-jobs start-task to job-task then ;
: run-meanwhile ( text length -- )
  check-jobs trim check-mail dup 0= abort" a job needs a command"  start-job ;
: meanwhile ( "line" -- ) 10 parse run-meanwhile ;

: jobs ( -- )
  check-jobs alone  job-total 0= if cr ." No jobs are running." cr exit then
  ['] nth-job room-of 0 do
    i job-runs? if cr i .job ." , " uptime i nth-job job-since @ - 1000 / 0 .r ."  s: " i .job-line then
  loop cr ;
: stop-job ( n -- )
  check-jobs alone 1-  dup 0 ['] nth-job room-of within if dup job-runs? else false then
  0= abort" there is no job with this number"  remove-job ;
\ Ctrl-C only ends the waiting.
: finish-jobs ( -- ) check-jobs begin job-total while wait-turn check-stop repeat ;

export meanwhile run-meanwhile jobs stop-job finish-jobs
