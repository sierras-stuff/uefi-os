\ What the desktop does for the processes of applications. None of these words knows a certain application, so
\ those of the system and those of the user have the same possibilities.
\
\ A process cannot wait for the user or for a command. So the kernel makes a note of what it wants, as a job for
\ the first task, and runs a word in the process when that is done.

0 0 service show-forth
0 1 service busy?  for-any-processor
: check-free ( -- ) busy? asking or abort" a command is still running" ;

\ ---- Commands. They run in the kernel and can do everything there, so an application needs permission for
\ them. ALLOW-COMMANDS (apps.fs) gives it.

: check-commands ( -- )
  caller process-rights @ may-command and 0= abort" this application may not run commands" ;
: check-line ( text length -- text length )
  dup max-line > abort" a command can have up to 200 characters"
  2dup bounds ?do i c@ bl < abort" a command is one line" loop ;
: enter-line-for ( text length -- ) check-commands check-free  borrow check-line enter-line ;
2 0 ' enter-line-for service-by enter-line

\ For a window where commands are typed: the output, the lines that have been entered, and keys

: lines-entered ( -- n ) history-count ;
0 1 service lines-entered  for-any-processor
: entered-line ( n -- text length ) dup 0 history-count within 0= abort" there is no such line"  history-line ;
: entered-line-for ( n -- text length ) check-commands entered-line answer ;
1 2 ' entered-line-for service-by entered-line
\ The numbers of the lines that there are. Both come together, as a command can print between two questions. It can even
\ print between two words here, if another processor does this, so then both are read again.
: transcript-range ( -- oldest newest )
  begin transcript-newest dup transcript-lines  over transcript-newest <> while 2drop drop repeat  - 1+ swap ;
0 2 service transcript-range  for-any-processor
0 1 service transcript-lines  for-any-processor
\ Several lines at once, from the one with this number on. Each has a line end, unless it continues in the next one. One
\ that is gone is empty.
create gathered-lines mail-size allot
0 value gathered-length
: transcript-part { line count | age -- text length }
  count 0 mail-size transcript-width 1+ / 1+ within 0= abort" these are too many lines"
  0 to gathered-length
  count 0 ?do
    transcript-newest line i + - to age
    age transcript  gathered-lines gathered-length + swap dup +to gathered-length  move
    age transcript-continues? 0= if 10 gathered-lines gathered-length + c!  1 +to gathered-length then
  loop gathered-lines gathered-length ;
: transcript-part-for ( line count -- text length ) transcript-part answer ;
2 2 ' transcript-part-for service-by transcript-part
\ The window tells its width to words that print lists.
: set-output-width ( n -- ) 20 max 250 min to output-width ;
: set-output-width-for ( n -- ) check-commands set-output-width ;
1 0 ' set-output-width-for service-by set-output-width

\ A window only gets typed keys while FOCUS is in it, and the desktop has the screen. Those for a command are handed over
\ to it, as far as there is room. Ctrl-W is never for a command, so that ends up in UI-KEY.
: gets-keys? ( focus -- flag )
  focus =  focus 0<> and  desktop-alive? and  ui-task @ desktop-task = and  open-question 0= and ;
: typed-key ( focus -- key | 0 ) gets-keys? typed? and if take-typed else 0 then ;
: hand-over ( focus -- key | 0 )
  gets-keys? 0= if 0 exit then
  begin typed? passed-room 0<> and while
    take-typed dup key-switch = if exit then  pass-key
  repeat 0 ;
: unread-key ( -- key | 0 ) passed-key ;
: typed-key-for ( focus -- key | 0 ) check-commands typed-key ;
1 1 ' typed-key-for service-by typed-key
: hand-over-for ( focus -- key | 0 ) check-commands hand-over ;
1 1 ' hand-over-for service-by hand-over
: unread-key-for ( -- key | 0 ) check-commands unread-key ;
0 1 ' unread-key-for service-by unread-key
: pass-typed ( focus -- ) \ in the process: all that was typed there
  ui-key key-switch = if drop exit then
  ui-key if ui-key pass-key then  hand-over to ui-key ;

\ Completion (completion.fs) works on a field
max-line field: unfinished-line
: complete-line ( text length cursor -- text length cursor printed? ) \ The cursor is a place in the text.
  { text length cursor | before printed? }
  cursor 0 length 1+ within 0= abort" the cursor is not in the line"
  field to before  text length unfinished-line set-field  cursor field-cursor !
  complete-name to printed?
  field-cursor @ to cursor  before to field  unfinished-line field-text  cursor printed? ;
: complete-line-for ( text length cursor -- text length cursor printed? )
  check-commands  >r borrow check-line r>  complete-line 2swap answer 2swap ;
3 4 ' complete-line-for service-by complete-line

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

\ Which application is for a file, from the line "kinds: png jpg" of its application file and the ending of the name
: name-ending { name length | at -- text length } \ after the last dot, or empty
  length to at
  begin at while
    -1 +to at  name at + c@ [char] . = if name length at 1+ /string exit then
  repeat name 0 ;
: same-letters? { text1 length1 text2 length2 -- flag } \ Capitals make no difference.
  length1 length2 <> if false exit then
  length1 0 ?do text1 i + c@ capital text2 i + c@ capital <> if false unloop exit then loop true ;
: has-kind? { ending length program | text left -- flag }
  program program-kinds count to left to text
  begin text left next-name dup while ending length same-letters? if 2drop true exit then to left to text repeat
  2drop 2drop false ;
: application-for { name length | entry -- title length } \ empty if there is none
  name length name-ending to length to name
  application-count 0 ?do
    i application to entry
    length 0<> entry entry-starter @ ['] start-program = and if
      name length entry entry-word @ has-kind? if i application-title unloop exit then
    then
  loop s" " ;
: application-for-service ( name length -- title length ) borrow application-for answer ;
2 2 ' application-for-service service-by application-for

\ Ctrl-W goes through the windows of all applications that have a file, such as the Forth window.
: window-after { xt | seen this -- xt | 0 } \ the first one for 0
  xt 0= to seen
  place-room 0 do
    i nth-place to this
    seen if this own-host if this exit then then
    this xt = if true to seen then
  loop 0 ;
: next-window ( -- ) caller-window window-after  ?dup 0= if 0 window-after then  ?dup if show-place then ;
0 0 service next-window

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
16 note-size table: nth-note  stays-in-kernel
0 value notes-written
: find-note { name length -- note | 0 }
  ['] nth-note room-of 0 do
    i nth-note dup note-stamp @ if dup note-name count name length text= if unloop exit then then drop
  loop 0 ;
: free-note ( -- note )
  ['] nth-note room-of 0 do i nth-note note-stamp @ 0= if i nth-note unloop exit then loop  ['] nth-note another-entry ;
: keep-note { text length name name-length | note -- }
  name-length 1 32 within 0= abort" a note needs a name of 1 to 31 characters"
  length max-note > abort" that is too long for a note"
  name name-length find-note dup 0= if drop free-note then to note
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
export typed-key pass-typed unread-key complete-line lines-entered entered-line transcript-range transcript-part set-output-width
export start enter-line run-text runs-text-of? start-application open-with application-for keep-note note
