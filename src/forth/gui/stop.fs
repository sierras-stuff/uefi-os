\ Turning the computer off or restarting it. Every process gets a signal first, and can save
\ its work, ask the user, or refuse. Nothing ends before all have agreed, so if the user cancels
\ the last question, everything is still there.

\ Asking the user, on the desktop or at the text prompt

: wait-for-choice ( -- )
  begin dialog-choice 0< while
    desktop-alive? 0= abort" the desktop has ended"  1 ms
  repeat ;
: ask-on-desktop ( -- choice )
  open-dialog ['] wait-for-choice catch close-dialog throw  dialog-choice ;

255 buffer: typed-name
: typed-choice ( -- choice ) \ 1 is the first. Esc is for the last
  begin
    key dup key-escape = if drop choice-count else [char] 0 - then
    dup 1 choice-count 1+ within 0=
  while drop repeat 1- ;
: ask-in-text ( -- choice )
  cr dialog-question count type cr
  choice-count 0 do i 1+ . i choice-text type 2 spaces loop
  typed-choice dup 1+ . cr
  dup 0= dialog-named and if
    ." Name: " typed-name dup 255 accept dialog-path place-text cr
  then ;

\ Returns the name that was typed, if there is one, and the number of the choice, from 0. The
\ last choice should be the one that changes nothing, as Esc stands for it.
\ Without a question, it is the error that has just happened. At the prompt, that stands above.
: on-desktop? ( -- flag ) in-desktop @ desktop-alive? and ;
: or-error ( question length -- question length )
  dup if exit then 2drop  on-desktop? if last-error else s" Try again?" then ;
: ask ( question length choices length name? -- name length choice )
  this-task first-task <> abort" only the first task can ask"
  to dialog-named  dialog-name clear-field  0 dialog-path c!
  99 min dialog-choices place-text  or-error 239 min dialog-question place-text
  on-desktop? if ask-on-desktop else ask-in-text then
  dialog-path count rot ;

\ Processes

: agreed? ( signal process -- flag )
  dup to asking  0 to asked
  tuck send-signal
  begin asked while
    drop asked-question count asked-choices count asked-name ask
    >r 2 pick mail r>                    \ process name length choice
    3 1 asked  0 to asked  6 pick in-process
  repeat nip ;
\ PROCESS-READY is 1 if it has agreed, and 2 if it could not even answer.
: ask-process ( signal process -- flag )
  dup process-ready @ 2 = if 2drop true exit then
  tuck ['] agreed? catch  0 to asking    \ process flag 0, or process x x error
  \ Ctrl-C at a question is for the command. Otherwise it is for a process that hangs.
  dup -28 = asked and if throw then
  if
    2drop 2 swap process-ready !
    ." A process could not get ready. Do this again to go on without it." cr
    false exit
  then
  tuck if 1 swap process-ready ! else drop then ;
: ask-all-again ( -- )
  alone first-process @ begin dup while
    dup process-ready @ 1 = if 0 over process-ready ! then  process-next @
  repeat drop ;
\ Looks at the list anew each time, as it can change while the user thinks.
: next-to-ask ( -- process | 0 )
  alone first-process @
  begin dup if dup process-ready @ else false then while process-next @ repeat ;
: processes-ready? ( -- flag )
  ask-all-again
  begin next-to-ask ?dup while stop-signal swap ask-process 0= if false exit then repeat true ;

\ The program that was entered at the prompt belongs to no process.

: save-choices ( -- text length ) s" Save|Don't save|Cancel" ;
: program-ready? ( -- flag )
  program-changed? 0= if true exit then
  s" Save what you defined at the prompt?"  current-file c@ 0=
  begin
    >r save-choices r> ask
    dup if nip nip 1 = exit then drop
    ['] save-program catch  dup -28 = if throw then
  while 2drop s" " true repeat true ;

: may-stop? ( -- flag )
  processes-ready? if program-ready? else false then
  dup 0= if ." The system goes on." cr then ;
: shutdown ( -- ) may-stop? if (shutdown) then ;
: reboot   ( -- ) may-stop? if (reboot) then ;
' reboot s" Restart" system-command
' shutdown s" Shut down" system-command

public shutdown reboot ask save-choices ask-process
