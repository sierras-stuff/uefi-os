\ Dividing the processors between processes. START-IN-PROCESS starts a word in a process without
\ waiting for it. From then on, SCHEDULE gives the process a processor whenever it can go on.
\
\ All of this runs on the first processor. The others only run a process until something interrupts
\ it, with RUN-ELSEWHERE. Then it has stopped, and SCHEDULE finds out why: it may have called a service,
\ caused an exception, or ended. Only a few services, which just read numbers, are done there (processes.fs). If more processes could go on than there are processors, those that
\ have run for some time are interrupted, so that all get their turns.

 64 offset: process-sp                   \ see struct process in process.c
176 offset: process-mail
184 offset: process-signal               \ the word that it runs for a signal, or 0
192 offset: process-ready                \ for stop.fs, like the values for questions
200 offset: process-next                 \ in the list that begins with FIRST-PROCESS
208 offset: process-state
216 offset: process-finished             \ whether FINISH-PROCESS can get the results
224 offset: process-since                \ since when it has run or could go on, in milliseconds
232 offset: process-processor            \ the last one that had it
240 offset: process-started              \ whether START-IN-PROCESS has started its word
248 offset: process-not-yet              \ whether its last service has to be tried again
256 offset: process-server               \ for servers.fs
264 offset: process-number               \ not used again for another one, unlike the address
272 offset: process-rights               \ bits, such as MAY-COMMAND
280 offset: process-owner                \ the process that this helps, or 0
288 offset: process-helper               \ then its memory, like that of a processor
296 offset: process-quiet                \ 0, or how long ATTEND-WAITING leaves it out: until this time, or -1 for a message
304 offset: process-command              \ the process of a command that it waits for, or 0 (kernel/gui/app-files.fs)
312 offset: process-program              \ the application whose file it loads, or 0 (kernel/gui/app-windows.fs)
320 offset: process-used                 \ the time that it has used, and since when, as SO-FAR reads it (usage.fs)
  1 constant may-command                 \ It can run commands in the kernel (kernel/gui/services.fs).

0 enum: state-free state-ready state-running state-stopped state-held state-waiting

10 constant slice-ms                     \ how long one can run if others wait

: process-exists? ( process -- flag )
  first-process @ begin dup while 2dup = if 2drop true exit then process-next @ repeat nip ;

\ While the kernel waits for a server, it may be in the middle of something, such as writing a file. A
\ service that another process calls could disturb that, so then only servers go on, and helpers, as they cannot
\ call any.
false value only-servers
: may-go-on? ( process -- flag )
  only-servers if dup process-server @ swap process-owner @ or 0<> else drop true then ;

\ The first process in a state. Of those that could go on, it is the one that has waited longest.
: find-state { state | process found -- process | 0 }
  first-process @ to process
  begin process while
    process process-state @ state =  process may-go-on? and if
      found 0= if process to found then
      process process-since @ found process-since @ < if process to found then
    then process process-next @ to process
  repeat found ;

\ When a process last got a processor or had a service done. Many services take only some microseconds, which is less than
\ going to sleep and waking up, so whoever waits stays awake for about a tenth of a millisecond after that.
0 value last-progress                    \ in cycles
300000 constant awake-cycles
: note-progress ( -- ) cycles to last-progress ;
: progress-soon? ( -- flag ) cycles last-progress - awake-cycles u< ;

\ ---- On the first processor, after a process has stopped

\ For a process that ATTEND-WAITING leaves out: it may have what it waits for.
: stir ( process -- ) false swap process-quiet ! ;
\ The kernel can have a process that waits for others to end what they do, as the desktop does for its windows.
0 value waits-for-ends
: run-ended ( -- ) waits-for-ends dup process-exists? if stir else drop then  note-progress ;
\ A process whose service is not done yet has to wait. The next ATTEND tries the same again. Ctrl-C is for
\ the task that waits, so it has to come after this, or it would end the process instead.
: attend ( process -- )
  undisturbed { process }
  state-held process process-state !
  process ['] (attend-process) catch     \ ended? 0, or an item and the error
  dup if nip process end-run run-ended exit then drop
  if 0 process end-run run-ended exit then
  process process-not-yet @ if state-waiting process process-state ! exit then
  note-progress
  uptime process process-since !  state-ready process process-state ! ;
\ Most of those that wait would only find out again that there is nothing yet, so they are left out. Whoever has
\ what a process waits for calls STIR, and a server also goes on after an interrupt or a change in memory.
$7fffffffffffffff constant whenever      \ a time for those that wait without a limit
: no-changes ( process -- flag ) drop false ;
' no-changes value changed-for          \ process -- flag: servers.fs sets this
: quiet? ( process -- flag )
  dup process-quiet @ dup 0> if uptime > else 0<> then
  if changed-for execute 0= else drop false then ;
: attend-waiting ( -- )
  first-process @ begin dup while
    dup process-state @ state-waiting =  over quiet? 0= and if dup may-go-on? if dup attend then then
  process-next @ repeat drop ;

\ ---- Giving processors to those that could go on

: set-running { processor process -- }
  note-progress  processor process process-processor !  uptime process process-since !
  state-running process process-state ! ;
: free-processor { process | last -- n | 0 } \ if possible the last one, which may still have its data
  process process-processor @ to last
  last if last free-processor? if last exit then then
  processor-total 1 ?do i free-processor? if i unloop exit then loop 0 ;
\ After this, the process belongs to the first processor again, so it comes last.
: has-stopped ( process -- ) state-stopped swap process-state ! ;
\ On another processor. Interrupts are off between two slices, so one that comes then ends the next slice at once.
: nothing-here ( process word -- flag ) 2drop false ;
' nothing-here value answered-here       \ whether the service has been done there: processes.fs sets this
: run-elsewhere ( process -- )
  begin dup run-slice  dup if over swap answered-here execute then 0= until  has-stopped ;
: run-on-other { process n -- }
  process n processor-tables add-processor-tables
  n process set-running  process ['] run-elsewhere n start-slice ;
\ Without other processors, or while this one has to wait anyway, it can do the same. That takes a
\ millisecond at most, as the timer interrupts the process.
: run-here ( process -- ) 0 over set-running  dup run-slice drop  has-stopped ;

: interrupt-longest { | process -- } \ if it has run long enough
  state-running find-state to process
  process 0= if exit then
  uptime process process-since @ - slice-ms < if exit then
  process process-processor @ ?dup if interrupt-processor then ;

: use-free-processors ( -- process | 0 ) \ returns one that could go on, too
  begin state-ready find-state dup if dup free-processor else 0 then ?dup while run-on-other repeat ;
: schedule ( -- )
  alone
  begin state-stopped find-state ?dup while attend repeat  attend-waiting
  use-free-processors if
    interrupt-longest  slice-ms recall-task  uptime slice-ms + processors-wanted !
  then ;
\ The same, for when nothing else has to be done here
: schedule-here ( -- )
  alone schedule  state-ready find-state ?dup if run-here then ;
\ Whether only an interrupt can change something for the processes. A processor that has one causes an interrupt here when the process stops.
: nothing-to-do? ( -- flag )
  progress-soon? if false exit then      \ That can be what somebody waits for.
  state-ready find-state  state-stopped find-state or 0= ;
\ For loops that wait for a process, or for a server
: help-processes ( -- ) schedule-here  nothing-to-do? if wait-turn then  check-stop ;
: schedule-servers ( -- nothing-to-do? ) \ Ctrl-C must not leave ONLY-SERVERS set.
  undisturbed only-servers  true to only-servers  schedule-here nothing-to-do?  swap to only-servers ;
: help-servers ( -- ) schedule-servers if wait-turn then  check-stop ;

\ ---- Waiting for a process, and ending it

: wait-for-process ( process -- ) \ until nothing runs there
  begin
    dup process-exists? 0= abort" there is no such process"
  dup process-state @ while
    dup process-state @ state-held = abort" the process is running"
    help-processes
  repeat drop ;

: interrupt-process { process -- } \ until it does not run
  begin process process-state @ state-running = while process process-processor @ interrupt-processor repeat ;
: stop-run { process -- } \ if something runs there
  process interrupt-process
  process process-state @ case
    state-free of endof  state-held of endof  -1 process end-run
  endcase ;
\ What the kernel has kept for a process has to go with it: servers.fs, sharing.fs.
16 cells buffer: when-ended  0 value when-ended-count
: when-process-ends ( xt -- ) \ process --
  when-ended-count cells when-ended + !  1 +to when-ended-count ;
: helper { n process | this -- helper | 0 } \ the nth, from 1
  first-process @ to this
  begin this while
    this process-owner @ process = if -1 +to n then  n 0= if this exit then  this process-next @ to this
  repeat 0 ;
\ Before memory of a process is taken away. A processor may remember where memory is until it stops.
: interrupt-helpers { process | n -- }
  begin 1 +to n  n process helper ?dup while interrupt-process repeat ;
: end-helpers { process -- } begin 1 process helper ?dup while dup stop-run (end-process) repeat ;
: end-process ( process -- )
  alone dup process-exists? if
    dup stop-run  dup end-helpers  when-ended-count 0 ?do dup i cells when-ended + @ execute loop
  then (end-process) ;

export stir whenever waits-for-ends
export process-program process-used process-rights may-command process-owner process-helper helper interrupt-helpers interrupt-process stop-run use-free-processors process-server process-number process-exists? process-next process-ready process-state
export help-processes help-servers schedule-servers
export process-finished schedule schedule-here
export wait-for-process finish-process end-process
