\ Helpers of a process: they run words for it on other processors, at the same time and in the same memory. For
\ the process, they are what other processors are for the kernel (kernel/drivers/processors.fs), so RUN-ON and
\ SHARED-LOOP work there, too. process.c makes them.
\
\ For the schedule, each is a process that has an owner. It has no variables of its own, not even a task, and
\ cannot use services. So it never has to wait, and it can go on whatever the kernel is doing.

31 constant most-helpers                 \ for one process
: helpers-wanted ( -- n ) processor-count 1- most-helpers min ;
variable telling
: tell-caller ( n address -- ) swap telling !  telling swap 8 caller copy-to-process ;
: tell-helper { n helper -- } helper process-helper @  n processor processor-memory  tell-caller ;
\ With a single processor, a process has the table all the same, with nobody in it but itself.
: helpers-for-caller ( -- )
  helpers-wanted { wanted }
  wanted 1+ 1 ?do
    i caller helper ?dup 0= if caller new-helper then  i swap tell-helper
  loop
  0 loop-owner tell-caller  wanted 1+ ['] processor-total >body tell-caller ;
0 0 ' helpers-for-caller service-by need-helpers

: caller-helper ( n -- helper ) dup 0> if caller helper else drop 0 then  dup 0= abort" there is no such helper" ;
\ The last work of the helper has set the word to 0, but the schedule may not know that it has stopped.
: start-caller-helper ( n -- )
  caller-helper dup process-state @ if not-yet then
  (start-helper)  use-free-processors drop ;
1 0 ' start-caller-helper service-by wake-processor
: wait-for-helper ( n time -- )
  uptime > swap caller-helper process-state @ 0<> and if not-yet then ;
2 0 ' wait-for-helper service-by wait-for-work
: stop-helper ( n -- )
  dup caller-helper stop-run
  caller-helper process-helper @ { memory }
  0 memory memory-word tell-caller  0 memory memory-work tell-caller ;
1 0 ' stop-helper service-by stop-processor
