\ What the desktop does for the processes of applications. None of these words knows a certain application, so
\ those of the system and those of the user have the same possibilities.
\
\ A process cannot wait for the user or for a command. So the kernel makes a note of what it wants, as a job for
\ the first task, and runs a word in the process when that is done.

0 0 service show-forth
0 1 service busy?
: check-free ( -- ) busy? asking or abort" a command is still running" ;

\ ---- Commands. They run in the kernel and can do everything there, so an application needs permission for
\ them. ALLOW-COMMANDS (apps.fs) gives it.

: check-commands ( -- )
  caller process-rights @ may-command and 0= abort" this application may not run commands" ;
: check-line ( text length -- text length )
  dup 1 max-line 1+ within 0= abort" a command needs 1 to 200 characters"
  2dup bounds do i c@ bl < abort" a command is one line" loop ;
: enter-line-for ( text length -- ) check-commands check-free  borrow check-line enter-line ;
2 0 ' enter-line-for service-by enter-line

\ A whole text, as LOAD does with a file. It does not become a part of the program. The word at the end gets the
\ place of the error, or -1 without one.
0 value text-process                     \ 0 for the kernel
0 value text-number                      \ of that process, as another one can get the same address
0 value run-text-start  0 value run-text-length
0 value text-done                        \ that word: offset --
create run-title max-path 1+ allot
: evaluate-text ( -- )
  run-text-start run-text-length evaluate  state @ abort" the last definition is not finished" ;
: tell-done ( offset -- )
  text-process 0= if text-done execute exit then
  text-process process-exists? if text-process process-number @ text-number = else false then
  if 1 0 text-done text-process in-process else drop then ;
: text-job ( -- )
  ." running " run-title count type cr
  loading @ { before }
  true loading !  ['] evaluate-text catch  before loading !
  if error-place run-text-start - else  0 transcript nip if cr then  -1 then
  run-text-start run-text-length free-file
  \ What was typed in the window of the application is not for the Forth window.
  begin passed-key 0= until  tell-done ;
: start-run ( text length title length xt process -- ) \ The memory of the text is for this alone.
  to text-process to text-done  max-path min run-title place-text  to run-text-length to run-text-start
  text-process if text-process process-number @ to text-number then
  ['] text-job job ! ;
: check-finished ( -- ) state @ abort" first finish the definition in the Forth window" ;
: run-text ( text length title length xt -- )
  check-finished  { text length title title-length does }
  text length keep-text title title-length does 0 start-run ;
: run-text-for ( text length title length xt -- )
  check-commands check-free check-finished
  >r borrow r> { text length title title-length does }
  text length caller from-process  title title-length does caller start-run ;
5 0 ' run-text-for service-by run-text
: runs-text-of? ( process -- flag ) text-process =  job @ ['] text-job = and ;
: own-text-runs? ( -- flag ) caller runs-text-of? ;
0 1 service own-text-runs?

\ ---- Other applications, by their names in the menu

: start-application ( title length -- ) check-application dup entry-word @ swap entry-starter @ execute ;
: start-application-for ( title length -- ) borrow start-application ;
2 0 ' start-application-for service-by start-application
\ Passes a text, such as the name of a file, to the word that OPENS-WITH has set.
: open-with { text length title title-length | entry opener -- }
  title title-length check-application to entry  entry entry-opener @ to opener
  entry entry-starter @ ['] start-program = if text length entry entry-word @ open-with-program exit then
  opener 0= abort" that application cannot open anything"
  text length opener execute ;
: open-with-for ( text length title length -- ) borrow 2swap borrow 2swap open-with ;
4 0 ' open-with-for service-by open-with

\ Ctrl-W goes through the windows of all applications that have a file, and then to the Forth window.
: window-after { xt | seen this -- xt | 0 } \ the first one for 0
  xt 0= to seen
  max-places 0 do
    i nth-place to this
    seen if this own-host if this exit then then
    this xt = if true to seen then
  loop 0 ;
: next-window ( -- ) caller-window window-after ?dup if show-place else show-forth then ;
0 0 service next-window
' next-window to other-window

\ ---- Questions. ASK-USER (kernel/system/processes.fs) also works without a signal. The flag of the last word
\ then means nothing.

0 value question-process
: question-job ( -- )
  question-process process-exists? 0= if exit then
  question-process to asking  true question-process ['] keep-asking catch  0 to asking
  ?dup if >r 2drop r> throw then drop ;
: begin-question ( -- ) caller to question-process  ['] question-job job ! ;
' check-free to check-question  ' begin-question to start-question

\ ---- Notes: short texts that stay after the process has ended, for its next one. They have names, and are gone
\ when the computer is turned off.

1000 constant max-note
structure
  cell: note-stamp                       \ when it was written, or 0 if the place is free
  cell: note-length
  32 bytes: note-name
  max-note bytes: note-text
end-structure note-size
16 constant max-notes
max-notes note-size table: nth-note
0 value notes-written
: find-note { name length -- note | 0 }
  max-notes 0 do
    i nth-note dup note-stamp @ if dup note-name count name length text= if unloop exit then then drop
  loop 0 ;
: oldest-note { | found -- note } \ or a free place
  0 nth-note to found
  max-notes 1 do i nth-note note-stamp @ found note-stamp @ < if i nth-note to found then loop  found ;
: keep-note { text length name name-length | note -- }
  name-length 1 32 within 0= abort" a note needs a name of 1 to 31 characters"
  length max-note > abort" that is too long for a note"
  name name-length find-note dup 0= if drop oldest-note then to note
  1 +to notes-written  notes-written note note-stamp !
  name name-length note note-name place-text  text note note-text length move  length note note-length ! ;
: note ( name length -- text length ) \ empty if there is none
  find-note dup if dup note-text swap note-length @ else drop s" " then ;
: keep-note-for ( text length name length -- ) borrow 2swap borrow 2swap keep-note ;
4 0 ' keep-note-for service-by keep-note
: note-for ( name length -- text length ) borrow note answer ;
2 2 ' note-for service-by note

\ At the prompt, the rest of the line is the name.
: start ( "title" -- ) rest-of-line start-application ;

export next-window
export start enter-line run-text runs-text-of? start-application open-with keep-note note
