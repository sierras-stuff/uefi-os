\ The files of applications (user/ui/app-files.fs). The kernel reads the title, what the application may do, and its
\ commands. The process of a window does the rest.

\ ---- Commands. A line "command: name file" in an application file makes a word for the prompt. After the name come
\ the arguments, or "nothing", and then the name of a word that gets them as texts. An argument is a file, an address, the
\ name of a computer, a word, a word that has to be defined (the command gets its address), or the rest of the line. That can be settings of the
\ file before it, as for SET. A line "offers: name text text" says what Tab can add to the rest of a line.
\
\ If the application has a window, the word runs in the one that was used last. Without a word, the command opens its
\ argument with the application. An application without a window always needs a word. That runs in a process of its
\ own, which ends with the command. The name stays when the application is gone, and then causes an error.

0 enum: no-kind file-kind address-kind computer-kind word-kind defined-kind line-kind settings-kind nothing-kind
names: argument-kinds
file-kind s" file" argument-kinds add-name
address-kind s" address" argument-kinds add-name
computer-kind s" computer" argument-kinds add-name
word-kind s" word" argument-kinds add-name
defined-kind s" defined" argument-kinds add-name
line-kind s" line" argument-kinds add-name
settings-kind s" settings" argument-kinds add-name
nothing-kind s" nothing" argument-kinds add-name

31 constant max-command-name
structure
  cell: command-program                  \ or 0
  cell: command-count                    \ how many arguments it has
  memory-size bytes: command-kinds       \ a number for each
  max-command-name 1+ bytes: command-name
  max-command-name 1+ bytes: command-action        \ the word in the process, or empty
  256 bytes: command-offers              \ texts for Tab, with the length in front
end-structure command-size
32 command-size table: nth-command
: argument-kind ( n command -- address ) command-kinds memory-at @ swap cells + ;
\ A process has the table, but not the memory with these numbers.
: kind-of ( n command-number -- kind )
  { n number }
  number 0 ['] nth-command room-of within 0= abort" there is no such command"
  n 0 number nth-command command-count @ within 0= abort" the command has no such argument"
  n number nth-command argument-kind @ ;
2 1 service kind-of
: last-kind ( command -- kind ) dup command-count @ 1- 0 max  swap argument-kind @ ;

\ The name of the word and the arguments share one piece of mail. Each is a counted text.
mail-size buffer: for-process
0 value for-process-length
: add-counted { text length -- }
  length 255 >  for-process-length length + 1+ mail-size > or abort" that text is too long"
  text length for-process for-process-length + place-text  length 1+ +to for-process-length ;
: take-argument ( kind -- text length )
  case
    file-kind of file-name endof
    line-kind of 10 parse trim endof
    settings-kind of 10 parse trim endof
    defined-kind of ' base @ swap decimal n>text rot base ! endof
    parse-name rot
  endcase ;
: take-arguments { number | command -- }
  number nth-command to command
  0 to for-process-length  command command-action count add-counted
  command command-count @ 0 ?do i number kind-of take-argument add-counted loop ;
: first-argument ( -- text length ) for-process count + for-process-length for-process c@ 1+ = if 0 else count then ;

: run-in-window { program n | process -- }
  program last-window ?dup 0= abort" no window of this application is open"
  window-process to process
  for-process for-process-length process mail drop  n  2 0 ['] run-in-app process in-process ;
: run-and-finish { n new -- }
  for-process for-process-length new mail drop  n  2 0 ['] run-program new start-in-process
  new wait-for-process  new finish-process ;
: run-without-window { program n | new before -- } \ Ctrl-C stops it, and nothing of it stays.
  key-reader to before  program new-process to new  new to key-reader
  n new ['] run-and-finish catch  dup if nip nip then
  before to key-reader  new end-process  throw ;
\ The same for a command in a process, such as that of a job. The process waits for this service until the command
\ is done. COMMAND-FOR runs again each time that the service is tried.
: end-child { process | child -- }
  process process-command @ to child  0 process process-command !
  child 0= if exit then
  child key-reader = if process to key-reader then  child end-process ;
' end-child when-process-ends
: finish-child { child -- } \ and throws its error
  child process-finished @ 0= if not-yet then
  child ['] finish-process catch dup if nip then  caller end-child  throw ;
: start-child { address length n | program child -- }
  caller process-started @ 0= abort" the kernel waits for this process, so a command cannot run"
  n 0 ['] nth-command room-of within if n nth-command command-program @ to program then
  program 0= abort" the application of this command is gone"
  program program-windowed @ abort" a process can only run commands without a window"
  address length check-mail borrow to length to address
  program new-process to child  child caller process-command !
  caller key-reader = if child to key-reader then
  address length child mail drop  n nth-command command-count @  2 0 ['] run-program child start-in-process ;
: command-for ( address length n -- )
  caller process-command @ ?dup if >r 2drop drop r> finish-child else start-child not-yet then ;
: ask-for-command ( address length n -- ) true abort" only a process needs this" ;
3 0 ' command-for service-by ask-for-command

\ For the system itself: the first command of this program, which has to take a file
: run-with-file { name length program | command -- }
  ['] nth-command room-of 0 do
    i nth-command command-program @ program =  command 0= and if i nth-command to command then
  loop
  command 0= abort" the application has no command"
  0 to for-process-length  command command-action count add-counted  name length add-counted
  program 1 run-without-window ;
: open-argument { program kind | text length -- }
  first-argument to length to text
  length if
    kind file-kind = if text length check-name to length to text then
    text length program open-with-program
  else program show-program then
  in-desktop @ 0=  starting 0= and if show-forth-behind  enter-desktop then ;
: run-app-command { n | command program -- }
  n nth-command to command  command command-program @ to program
  program 0= abort" the application of this command is gone"
  user-mode c@ if program program-windowed @ abort" a process can only run commands without a window" then
  n take-arguments
  user-mode c@ if for-process for-process-length n ask-for-command exit then
  program program-windowed @ 0= if program command command-count @ run-without-window exit then
  command command-action c@ if program command command-count @ run-in-window exit then
  program  0 command argument-kind @  open-argument ;

: new-command ( n "name" -- ) create , does> @ run-app-command ;
\ Runs a word that reads what follows it, with this text instead of the line.
: with-source { text length xt | old-text old-length old-in -- }
  (source-text) @ to old-text  (source-length) @ to old-length  >in @ to old-in
  text (source-text) !  length (source-length) !  0 >in !
  xt catch  old-text (source-text) !  old-length (source-length) !  old-in >in !  throw ;
: system-word-in? { name length list -- flag } \ The words of the user do not count, except before the first time.
  0 words-for-applications noted-list @ if list ['] words-for-applications noted-place to list then
  list if name length list find-in 0<> else false then ;
: system-word? { name length -- flag } \ also one in a wordlist that is not available now
  name length forth-list system-word-in? if true exit then
  name length root-list system-word-in? if true exit then
  part-count 0 ?do
    i >part @ command-list <> if name length i >part @ system-word-in? if true exit then then
  loop false ;
: offer-line ( -- ) \ the texts after OFFERS: in the application file
  line-completer completed-word @ >body @ nth-command command-offers count { text length }
  begin text length next-name dup while offer  to length to text repeat  2drop 2drop ;
: offer-computers ( -- ) argument-number if offer-line else offer-earlier then ;

\ The dictionary never gets a second word of the same name, as read-applications can run often.
: define-command { n | command changes word -- } \ This is no part of the program that is typed at the prompt.
  n nth-command to command  definition-changes @ to changes
  command command-name count command-list find-in to word
  word 0= if
    n  command command-name count ['] new-command with-source  newest to word  word command-list move-word
  then
  command last-kind settings-kind = if ['] offer-settings else 0 command argument-kind @ case
    address-kind of ['] offer-addresses endof
    computer-kind of ['] offer-computers endof
    word-kind of ['] offer-words endof
    defined-kind of ['] offer-words endof
    line-kind of ['] offer-line endof
    ['] offer-files swap
  endcase then
  command last-kind dup line-kind =  swap settings-kind = or if any-number else command command-count @ then  word add-completer
  changes definition-changes ! ;

: command-place { name length | free -- n } \ A name keeps its place, as the word has the number.
  -1 to free
  ['] nth-command room-of 0 do
    i nth-command command-name count name length text= if i exit then
    free 0<  i nth-command command-name c@ 0= and if i to free then
  loop
  free 0< if ['] nth-command room-of else free then ;
0 value reading-program                  \ the one whose file is read
0 value background-program               \ the one with "job: background" (background.fs), or 0
: check-command-name ( name length -- name length )
  dup 1 max-command-name 1+ within 0= abort" a command needs a name of 1 to 31 characters"
  2dup system-word? abort" a command has the name of a word of the system" ;
: take-kinds { line length command | name size kind -- line length } \ as many as there are
  0 command command-count !  no-kind  8 command command-kinds need-memory !
  begin
    line length next-name to size to name 2drop
    name size argument-kinds find-name
  while
    to kind  name size + line - line length rot /string to length to line
    kind nothing-kind <> if
      kind  command command-count @ 1+ cells command command-kinds need-memory drop
      command command-count @ command argument-kind !  1 command command-count +!
    then
  repeat line length ;
: check-command { command -- } \ what has to be there depends on the kind of application
  command command-action c@ if exit then
  reading-program program-windowed @ 0= abort" a command without a window needs the name of a word"
  command command-count @ 1 > abort" a command with several arguments needs the name of a word" ;
: note-command { line length | name size n command -- }
  line length next-name to size to name  to length to line
  name size check-command-name 2drop
  name size command-place to n  n ['] nth-command need-entry to command
  command command-program @ dup 0<> swap reading-program <> and abort" another application has that command"
  0 command command-offers c!
  line length command take-kinds  next-name max-command-name min command command-action place-text
  nip abort" a command has a name, its arguments and the name of a word"
  command check-command
  name size command command-name place-text  reading-program command command-program !
  n define-command ;
: note-offers { line length | name size n command -- } \ comes after the line of the command
  line length next-name to size to name  to length to line
  name size command-place to n
  n ['] nth-command room-of < if n nth-command else 0 then to command
  command if command command-program @ reading-program = else false then 0= abort" the line offers: needs a command of this file"
  line length trim 255 min to length to line
  line length command command-offers place-text ;
: has-command? { program -- flag }
  ['] nth-command room-of 0 do i nth-command command-program @ program = if true exit then loop false ;
: forget-commands ( program | 0 -- ) \ of this one, or all
  ['] nth-command room-of 0 do
    dup 0=  over i nth-command command-program @ = or if 0 i nth-command command-program ! then
  loop drop ;

\ ---- Finding the files

: app-file? ( name length -- flag ) dup 4 > if dup 4 - /string s" .app" text= else 2drop false then ;
: same-program? { name length system? program -- flag }
  program program-system @ system? =  program program-file count name length text= and ;
: note-app { name length system? | free program -- } \ One that is known keeps its place, as it may have windows.
  name length app-file? 0= if exit then
  ['] nth-program room-of 0 do
    i nth-program to program
    name length system? program same-program? if exit then
    free 0= program program-file c@ 0= and if program to free then
  loop
  free 0= if ['] nth-program another-entry to free then
  system? free program-system !  name length free program-file place-text ;
: note-disk-app ( name length size folder? -- ) nip if 2drop else false note-app then ;
: note-all-apps { | file -- }
  first-file to file
  begin file while
    file file-text file file-name-length @ true note-app  file file-link @ to file
  repeat
  data-drive 0< shared-drive 0< and 0= if s" " ['] note-disk-app each-file then ;

: windows-line ( text length -- n ) \ 1 if there is none
  s" windows:" value-of-key dup 0= if 2drop 1 exit then
  2dup s" any" text= if 2drop any-number exit then
  text>n 0= if 0 then  dup 1 < abort" the line windows: needs a number from 1 on, or any" ;
: note-job { job length program -- } \ Of several applications for the same job, the first one gets it.
  job length s" prompt" text=  prompt-program 0= and if program to prompt-program then
  job length s" background" text=  background-program 0= and if program to background-program then ;
create app-category max-category 1+ allot
\ Returns the title, which stays in memory until the next one is read, like the category.
: read-program { program | text length -- title length }
  program to reading-program
  program program-file count  program program-system @ if read-part else read-file then  to length to text
  text length s" may:" value-of-key s" run commands" text= if may-command else 0 then program program-rights !
  text length s" start:" value-of-key nip 0<> program program-windowed !
  text length s" opens:" value-of-key nip 0<> program program-opens !
  text length s" kinds:" value-of-key max-kinds min program program-kinds place-text
  text length s" job:" value-of-key program note-job
  text length windows-line program program-windows !
  text length s" title:" value-of-key max-title min app-title place-text
  text length s" category:" value-of-key max-category min app-category place-text
  text length s" command:" ['] note-command each-value
  text length s" offers:" ['] note-offers each-value
  program program-system @ 0= if text length free-file then
  app-title count ;
: register-program { program -- } \ One without a window only has commands.
  program read-program
  program program-windowed @ if 
    program ['] start-program 2swap register
    app-category count dup 0= if 2drop s" Programs" then  app-title count set-category exit
  then  2drop
  program has-command? 0= abort" an application needs a line with start or command" ;
: leave-menu { program | n -- }
  begin n application-count < while
    n application entry-word @ program = if n application-title unregister else 1 +to n then
  repeat ;
: free-programs ( -- ) \ those without a window
  ['] nth-program room-of 0 do
    i nth-program dup leave-menu  dup window-count if drop else 0 swap program-file c! then
  loop ;
: leave-out ( program -- )
  dup forget-commands  dup program-file count type ."  is left out of the menu" cr  0 swap program-file c! ;
\ Reads all application files again. One that cannot be used is left out, and the error has been printed.
: read-applications ( -- )
  alone free-programs  0 forget-commands  0 to prompt-program  0 to background-program  ['] note-all-apps catch drop
  ['] nth-program room-of 0 do
    i nth-program dup program-file c@ if
      ['] register-program catch if i nth-program leave-out drop then
    else drop then
  loop ;

export read-applications
