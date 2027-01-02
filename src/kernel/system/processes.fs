\ Processes: words that run in user mode, where the processor does not let them disturb the
\ rest of the system.
\
\ A process has a copy of the dictionary, as it was when the process was made. process.c does
\ that, and switches to user mode. What this file adds is how a process reaches what it has no
\ copy of. Some words, the services, are carried out by the kernel when a process uses them.
\ The kernel must not trust it, so a service gets a text that has been copied from the process
\ by a word that checks each address.

\ The table of services

structure
  cell: service-word
  cell: service-does                     \ the word that the kernel runs for it
  cell: service-in                       \ how many numbers that takes
  cell: service-out                      \ and how many it returns
  cell: service-before                   \ the machine code of the word in the kernel
  cell: service-next                     \ in the list of those for any processor
  cell: service-there                    \ what another processor does for it, or 0 for the same as the first one: see direct.fs
end-structure service-size
128 service-size table: nth-service
0 value service-count

: add-service ( in out xt word -- )
  alone { in out xt word | new }
  service-count ['] nth-service need-entry to new
  word new service-word !  xt new service-does !
  in new service-in !  out new service-out !  word >code @ new service-before !  1 +to service-count ;
\ The kernel runs the word itself. That is only right for one that takes no addresses.
: service ( in out "name" -- ) ' dup add-service ;
\ It runs another one, which gets the same numbers.
: service-by ( in out xt "name" -- ) ' add-service ;

: find-service { word -- service }
  service-count 0 ?do
    i nth-service service-word @ word = if i nth-service exit then
  loop true abort" a process has called something that is no service" ;

\ Moving numbers between its stack and that of the kernel. Both have the last one at the lowest
\ address.

0 value caller                           \ the process that a service works for
16 cells buffer: numbers
: take-numbers { n -- i*x }
  caller process-sp @  numbers  n cells  caller copy-from-process
  n cells caller process-sp +!
  begin n while  -1 +to n  n cells numbers + @  repeat ;
: give-numbers ( j*x n -- )
  { n }
  n 0 ?do i cells numbers + ! loop
  n cells negate caller process-sp +!
  numbers  caller process-sp @  n cells  caller copy-to-process ;

\ Texts. BORROW copies one from the process, until the service is done. LEND gives it a copy of one
\ of the kernel, which the process has to free. SERVICE-MEMORY is for a service that
\ needs memory for something else.

structure
  cell: borrowed-text
  cell: borrowed-pages
end-structure borrowed-size
8 borrowed-size table: nth-borrowed
0 value borrowed-count
: text-pages ( length -- n ) 4095 + 4096 / 1 max ;
: service-memory { length | text entry -- address } \ until the service is done
  length 0<  length text-pages pages-free > or abort" there is not enough memory"
  borrowed-count ['] nth-borrowed need-entry to entry
  length text-pages pages to text  text 0= abort" there is not enough memory"
  text entry borrowed-text !  length text-pages entry borrowed-pages !  1 +to borrowed-count
  text ;
: borrow { address length | text -- text length }
  length service-memory to text
  address text length caller copy-from-process  text length ;
: return-borrowed ( n -- ) \ all but the first n
  begin borrowed-count over > while
    -1 +to borrowed-count
    borrowed-count nth-borrowed  dup borrowed-text @ swap borrowed-pages @ free-pages
  repeat drop ;

: to-process { text length address process -- address length }
  text address length process copy-to-process  address length ;
: lend ( text length -- address length )
  dup text-pages caller process-pages dup 0= abort" there is not enough memory"
  caller to-process ;

\ The kernel can leave a short text for a process on a page of its own. The two halves are for
\ what a word is started with, and for what a service returns. Each keeps only the last text.
2048 constant mail-size
: check-mail ( length -- length ) dup mail-size > abort" that text is too long" ;
: mail { text length process -- address length }
  text length check-mail  process process-mail @  process to-process ;
: answer ( text length -- address length )
  check-mail  caller process-mail @ mail-size + caller to-process ;

\ Carrying out a service, which can itself run another process. A service that cannot do its work yet
\ says NOT-YET. The numbers are then still on the stack of the process, and the same is tried again
\ until it works. So such a service must not have changed anything before that. For IN-PROCESS, the
\ kernel waits here, and servers go on. A process that was started waits on its own.

-100 constant not-yet-code                \ errors.c has it, too
: not-yet ( -- ) not-yet-code throw ;
: carry-out { word | does -- }
  word find-service to does
  does service-in @ take-numbers  does service-does @ execute  does service-out @ give-numbers ;
: try-service { process word | old-caller old-count sp thrown -- done? }
  caller to old-caller  borrowed-count to old-count  process process-sp @ to sp
  process to caller  word ['] carry-out catch dup to thrown if drop then
  old-count return-borrowed  old-caller to caller
  thrown not-yet-code = if sp process process-sp ! false exit then
  thrown throw true ;
: handle-call ( process word -- )
  alone { process word }
  false process process-not-yet !  false process process-quiet !         \ also after an error
  begin process word try-service 0= while
    process process-started @ if true process process-not-yet ! exit then
    help-servers
  repeat ;
' handle-call call-handler !

\ Services for any processor. The others can do a service themselves if that only reads some numbers, such as BUSY?.
\ Then the process goes on at once, while the first processor does something else. So the numbers can change at any
\ moment while such a word reads them. It cannot use CALLER, must not wait or cause an error, and changes nothing.

0 value any-services                     \ the last one, or 0
: last-service ( -- service ) service-count 1- nth-service ;
: add-any ( xt -- ) last-service service-there !  any-services last-service service-next !  last-service to any-services ;
: for-any-processor ( -- ) last-service service-does @ check-support  0 add-any ;      \ the last service
\ Another word does it on other processors, and gets the process: "process -- next". NEXT is as for DO-THERE (schedule.fs).
: done-there-by ( xt -- ) dup check-support add-any ;
: any-service { word | service -- service | 0 }
  any-services to service
  begin service while
    service service-word @ word = if service exit then  service service-next @ to service
  repeat 0 ;
\ After a wrong address, the first processor tries the same, and reports the error.
: do-here { process service | place items -- done? }
  service service-in @ 0 ?do 0 loop  sp@ to items  process process-sp @ to place
  process place items service service-in @ cells take-process 0= if
    service service-in @ 0 ?do drop loop  false exit
  then
  service service-does @ execute  sp@ to items
  service service-in @ service service-out @ - cells +to place
  process place items service service-out @ cells give-process to items
  service service-out @ 0 ?do drop loop
  items if place process process-sp ! then  items ;
: do-any-service { process word | service -- next }
  word any-service to service
  service 0= if 0 exit then
  service service-there @ ?dup if process swap execute exit then
  process service do-here if process else 0 then ;
' do-any-service to do-there

\ Making and using a process

create service-code runs-in-kernel ,
create no-processors 0 ,
: process ( -- process )
  alone new-process
  no-processors ['] processor-total >body  8  3 pick copy-to-process
  service-count 0 ?do
    service-code  i nth-service service-word @ >code  8  3 pick copy-to-process
  loop ;

\ From then on, the process runs the word itself.
: no-service ( xt process -- ) >r >code dup 8 r> copy-to-process ;

\ Runs a word there that takes and returns the given numbers of numbers. What it throws is
\ thrown here. Until it ends, no other task gets a turn.
: in-process ( i*x in out xt process -- j*x ) alone dup wait-for-process (in-process) ;
\ This does not wait. FINISH-PROCESS gets the results, once PROCESS-FINISHED is true.
: start-in-process ( i*x in out xt process -- ) alone dup wait-for-process (start-in-process) ;

\ One value of the process, by the address that it has in both
variable passing
: send-value ( n address process -- )
  alone { address process }  passing !  passing address 8 process copy-to-process ;
: get-value ( address process -- n )
  alone { address process }  address passing 8 process copy-from-process  passing @ ;

\ Copies a text that the process has, into memory that FREE-FILE gives back
: from-process ( address length process -- text length )
  alone caller >r to caller
  ['] borrow catch  r> to caller  throw
  -1 +to borrowed-count ;                \ keep it

\ The same for a text of the kernel
: keep-text { address length | text -- text length }
  length text-pages pages to text  text 0= abort" there is not enough memory"
  address text length move  text length ;

\ For services that fill memory of the process
: to-caller ( text address length -- ) caller copy-to-process ;

: type-borrowed ( address length -- ) borrow type ;
2 0 ' type-borrowed service-by type
1 0 service emit
0 0 service cr
: caller-pages ( n -- address | 0 ) caller process-pages ;
1 1 ' caller-pages service-by pages
1 1 ' caller-pages service-by (more-pages)
: free-caller-pages ( address n -- ) caller interrupt-helpers  caller free-process-pages ;
2 0 ' free-caller-pages service-by free-pages
\ Machine code that a process makes. It is on pages that the process can run and not write.
: code-pages-for ( n -- address | 0 ) caller process-code ;
1 1 ' code-pages-for service-by (code-pages)
: put-code-for ( from to length -- ) { from to length }  from length borrow  to swap caller write-code ;
3 0 ' put-code-for service-by (put-code)
: report-borrowed ( name length message length -- ) borrow 2swap borrow 2swap (report) ;
4 0 ' report-borrowed service-by (report)
: sleep-for-caller ( time -- ) dup uptime > if caller process-quiet ! not-yet then drop ;
1 0 ' sleep-for-caller service-by sleep-until

\ A process that runs for a command, also with SAFELY, can read keys, as the command could. All others get theirs from their windows.
0 value key-reader                       \ that process
: caller-key? ( -- flag ) \ The service can run in any task, so KEY? would not do.
  caller key-reader <> abort" only the process of a command can read keys"
  passed-count if true else ui-task @ 0= typed? and then ;
0 1 ' caller-key? service-by key?
: caller-key ( -- char ) caller-key? 0= if not-yet then  passed-count if passed-key else take-typed then ;
0 1 ' caller-key service-by key
1 0 service show-cursor
0 0 service erase-char

\ Signals. The kernel tells a process that something is about to happen, and the process
\ decides what to do. A process says with ON-SIGNAL which of its words that is for:
\ "signal -- flag". The flag is the answer.

\ For both, true means that it has nothing to lose, or no longer.
1 constant stop-signal                   \ the system will stop
2 constant close-signal                  \ its window will close, and the process will end

: on-signal ( xt -- ) true abort" only a process can get signals" ;
: on-signal-for ( xt -- ) caller process-signal ! ;
1 0 ' on-signal-for service-by on-signal
: send-signal { signal process | does -- flag } \ true from one without a word for signals
  process process-exists? 0= abort" there is no such process"
  process process-signal @ to does  does 0= if true exit then
  process process-server @ if true exit then             \ It never has time for this.
  signal 1 1 does process in-process ;

\ Instead of an answer, it can have the user asked, as the kernel can wait and a process cannot.
\ The choices have a | between them. With a name, the user can also type one, for a file. The
\ word gets that and the number of the choice, from 0: "name length choice -- flag". It can ask
\ again. An empty question shows the last error. STOP.FS does the asking.

0 value asking                           \ the process that may do this now
0 value asked                            \ the word, if it has asked
\ Without a signal, the question comes later. The desktop sets these two (kernel/gui/services.fs).
0 value check-question                   \ causes an error if that is not possible now
0 value start-question
false value asked-name
240 buffer: asked-question  100 buffer: asked-choices
: ask-user ( question length choices length name? xt -- )
  true abort" only a process can ask" ;
: ask-user-for ( question length choices length name? xt -- )
  caller asking = { signalled? }
  signalled? 0= if check-question ?dup 0= abort" nobody can be asked now" execute then
  >r to asked-name
  borrow 99 min asked-choices place-text  borrow 239 min asked-question place-text
  r> to asked  signalled? 0= if start-question execute then ;
6 0 ' ask-user-for service-by ask-user

\ Runs a word in a process of its own. It can take long, or wait. Other tasks go on, such as the one of the desktop,
\ and the drivers, so Ctrl-C can stop it.
: run-and-wait { xt helper -- }
  0 0 xt helper start-in-process  helper wait-for-process  helper finish-process ;
: run-apart ( xt -- )
  key-reader process { xt before helper }  helper to key-reader
  xt helper ['] run-and-wait catch  dup if nip nip then  before to key-reader  helper end-process  throw ;
\ The same for a word that is not trusted. It can print and read keys, and cannot change anything outside.
: safely ( "name" -- ) ' run-apart ;

export process in-process start-in-process safely run-apart service service-by for-any-processor done-there-by not-yet no-service
export borrow lend answer mail check-mail mail-size
export service-memory
export send-value get-value from-process keep-text to-caller caller process-signal
export key-reader
export stop-signal close-signal on-signal ask-user send-signal
export check-question start-question asking asked asked-name asked-question asked-choices
