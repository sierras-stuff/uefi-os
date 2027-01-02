\ Jobs: lines that run in processes of their own, while the prompt accepts others.
new
look-inside

\ The prompt is free at once. What a job prints appears when it gets that far, and its end is announced.
cr meanwhile 200 ms cr 6 7 * . cr
\ expect: job 1 has started
jobs
\ expect: job 1, 0 s: 200 ms cr 6 7 * . cr
T{ job-total -> 1 }T
finish-jobs
\ expect: 42 
\ expect: job 1 is done: 200 ms cr 6 7 * . cr
T{ job-total -> 0 }T
jobs
\ expect: No jobs are running.

\ Jobs run at the same time, in processes, and know the words that the user has defined. A number is used again once its job has ended.
variable tally  5 tally !
: wait-and-count ( -- ) 300 ms 1 tally +! tally @ cr ." counted to " . cr ;
: run-four { | start -- ms } uptime to start
  4 0 do s" wait-and-count" run-meanwhile loop finish-jobs  uptime start - ;
run-four 1000 < cr ." at the same time: " . cr
\ expect: at the same time: -1 
T{ tally @ -> 5 }T
\ More of them than the table has entries at first
: many 20 0 do s" 1000 ms" run-meanwhile loop job-total ;
T{ many -> 20 }T
finish-jobs
\ expect: job 20 is done: 1000 ms
\ The task that looks after jobs ends shortly after the last one.
T{ 50 ms pages-free s" 1 drop" run-meanwhile finish-jobs 50 ms pages-free = -> true }T

\ While one is calculating, the first task goes on. This also holds with a single processor.
: endless begin again ;
meanwhile endless
: count-up 0 20 ms 1000 0 do 1+ loop ;
T{ count-up job-total -> 1000 1 }T
stop-job
\ expect: error: stack underflow
1 stop-job
T{ job-total -> 0 }T
1 stop-job
\ expect: error: there is no job with this number
0 stop-job
\ expect: error: there is no job with this number

\ Errors end only the job.
meanwhile nonsense7
finish-jobs
\ expect: error: nonsense7 is not defined
\ expect: job 1 has failed: nonsense7
meanwhile 0 0 /
finish-jobs
\ expect: error: divide error
\ expect: job 1 has failed: 0 0 /
meanwhile : unfinished 1
finish-jobs
\ expect: error: the line ends in the middle of a definition
meanwhile key
finish-jobs
\ expect: error: only the process of a command can read keys
meanwhile
\ expect: error: a job needs a command
\ Only the kernel has jobs.
meanwhile meanwhile 1 .
finish-jobs
\ expect: error: a process cannot use jobs

\ What a job defines goes with it, but its files stay.
meanwhile : of-the-job 7 ; s" from a job" s" shared:job.txt" write-file
finish-jobs
T{ s" shared:job.txt" read-file 2dup s" from a job" text= -rot free-file -> true }T
delete shared:job.txt
of-the-job
\ expect: error: of-the-job is not defined

\ A job can run the commands of applications. Such a command has a process of its own, which ends with the job.
meanwhile help dup
finish-jobs
\ expect: job 1 is done: help dup
meanwhile see nonsense8
finish-jobs
\ expect: error: nonsense8 is not defined
\ expect: job 1 has failed: see nonsense8
T{ key-reader -> 0 }T

\ Turning off asks first.
meanwhile endless
cr jobs-ready? cr ." ready: " . cr
2
\ expect: Jobs are still running. Stop them?
\ expect: ready: 0 
cr jobs-ready? cr ." ready: " . cr
1
\ expect: ready: -1 
1 stop-job
T{ jobs-ready? -> true }T
new
