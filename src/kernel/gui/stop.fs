\ Turning the computer off or restarting it. Every process gets a signal first, and can save
\ its work, ask the user, or refuse. Nothing ends before all have agreed, so if the user cancels
\ the last question, everything is still there.

\ Processes

\ As long as the process asks, the flag of the last answer replaces the one before.
: keep-asking { process | choice -- } \ flag -- flag
  begin asked while
    drop asked-question count asked-choices count asked-name ask to choice
    process process-exists? 0= if 2drop true exit then
    process mail choice  3 1 asked  0 to asked  process in-process
  repeat ;
: agreed? { signal process -- flag }
  process to asking  0 to asked  signal process send-signal  process keep-asking ;
\ PROCESS-READY is 1 if it has agreed, and 2 if it could not even answer.
: ask-process { signal process -- flag }
  process process-ready @ 2 = if true exit then
  signal process ['] agreed? catch  0 to asking          \ flag 0, or two items and the error
  \ Ctrl-C at a question is for the command. Otherwise it is for a process that hangs.
  dup -28 = asked and if throw then
  if
    2drop 2 process process-ready !
    ." A process could not get ready. Do this again to go on without it." cr
    false exit
  then
  dup if 1 process process-ready ! then ;
: ask-all-again ( -- )
  alone first-process @ begin dup while
    dup process-ready @ 1 = if 0 over process-ready ! then  process-next @
  repeat drop ;
\ Looks at the list anew each time, as it can change while the user decides.
: next-to-ask ( -- process | 0 )
  alone first-process @
  begin dup if dup process-ready @ else false then while process-next @ repeat ;
: processes-ready? ( -- flag )
  ask-all-again
  begin next-to-ask ?dup while stop-signal swap ask-process 0= if false exit then repeat true ;

\ A window with a process closes.
: close-app-job ( -- )
  closing-app own-host ?dup if
    close-signal swap host-process @ ask-process if closing-app close-window then
  then ;
' close-app-job to close-app-word

\ The program that was entered at the prompt belongs to no process.

: save-choices ( -- text length ) s" Save|Don't save|Cancel" ;
: program-ready? ( -- flag )
  program-changed? 0= if true exit then
  s" Save what was defined at the prompt?"  current-name nip 0=
  begin
    >r save-choices r> ask
    dup if nip nip 1 = exit then drop
    ['] save-program catch  dup -28 = if throw then
  while 2drop s" " true repeat true ;

\ A job has nothing to answer with, so the user decides.
: jobs-ready? ( -- flag )
  job-total 0= if true exit then
  s" Jobs are still running. Stop them?" s" Stop them|Cancel" false ask  nip nip 0= ;

: may-stop? ( -- flag )
  jobs-ready? if processes-ready? else false then  dup if drop program-ready? then
  dup 0= if ." The system goes on." cr then ;
\ With ALONE, nobody asks for more after the last file is written.
: turn-off ( -- ) alone ['] finish-files catch drop  (shutdown) ;
: restart  ( -- ) alone ['] finish-files catch drop  (reboot) ;
: shutdown ( -- ) may-stop? if turn-off then ;
: reboot   ( -- ) may-stop? if restart then ;
' reboot s" Restart" system-command
' shutdown s" Shut down" system-command

export shutdown reboot save-choices ask-process
