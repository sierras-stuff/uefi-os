\ Processes that run at the same time. The first processor starts words in them, and SCHEDULE divides
\ the processors between them. With only one, they take turns.
new
look-inside system-words internals
variable held-number  7 held-number !
\ Services, which have to be there before the processes.
: spread ( a b -- b a sum ) 2dup + held-number @ + >r swap r> ;
2 3 service spread  for-any-processor
: many-spread ( n -- total ) 0 swap 0 ?do 5 i spread + + + loop ;
: too-few ( -- ) spread ;
: new-line cr ;
0 0 service new-line
: sum ( n -- sum ) 0 swap 0 ?do i + loop  held-number @ + ;
: throws 44 throw ;
: speak ." from inside" cr ;
: divide 1 0 / ;
: endless begin again ;
code endless-code .again: jmp .again end-code
: get-pages ( n -- ) 0 ?do 1 pages 1 free-pages loop ;
: turn ( a b c -- c b a ) swap rot ;
process constant one  process constant two  process constant three  process constant four
: results ( process -- j*x ) dup wait-for-process finish-process ;

\ Starting a word does not wait for it. The results come later, and only once.
T{ 1000 1 1 ' sum one start-in-process  one results -> 499507 }T
T{ 1 2 3 3 3 ' turn one start-in-process  one results -> 3 2 1 }T
one finish-process
\ expect: error: the process has no results
0 0 ' throws one start-in-process
T{ one ' results catch nip -> 44 }T
0 0 ' speak one start-in-process one results
\ expect: 0 0 ' speak one start-in-process one results from inside
0 0 ' divide one start-in-process one results
\ expect: error: divide error

\ Another word can run there in between, as long as nobody has taken the results.
T{ 10 1 1 ' sum one start-in-process  1 2 3 3 3 ' turn one in-process  one results -> 3 2 1 52 }T

\ More processes than processors, which are interrupted many times. All get the right results.
: start-sum ( process -- ) >r 300000 1 1 ['] sum r> start-in-process ;
: right? ( process -- flag ) results 44999850007 = ;
: sums ( -- flag )
  one start-sum two start-sum three start-sum four start-sum
  one right? two right? and three right? and four right? and ;
: many-sums ( n -- ) 0 ?do sums 0= if ." wrong" cr then loop ;
T{ 50 many-sums -> }T

\ An endless word keeps no processor from the others, neither in Forth nor in machine code.
0 0 ' endless one start-in-process  0 0 ' endless-code two start-in-process
: others ( -- flag ) three start-sum four start-sum three right? four right? and ;
T{ others -> true }T
T{ one process-finished @ two process-finished @ -> 0 0 }T

\ While a process runs on another processor, the first one sleeps most of the time. With only one processor, there is nothing to measure.
two stop-run
: waiting-share ( ms -- n ) \ how many thousandths of this time the first processor is busy
  cycles 0 over processor-cycles { ms start before | now }
  uptime ms + begin help-processes uptime over > until drop
  cycles to now  0 now processor-cycles before - 1000 * now start - / ;
: least-share ( -- n ) 1000 5 0 do 100 waiting-share min loop ;     \ The host can be busy with something else.
\ The next lines are typed only after that, as receiving them is work, too.
cr least-share value measured-share ." measured" cr
\ until: measured
T{ measured-share 500 <  processor-total 1 = or -> true }T

\ Such a process can be ended while it runs.
schedule one end-process
T{ schedule two end-process one process-exists? two process-exists? -> false false }T
one end-process
\ expect: error: there is no such process

\ Services run on the first processor, one at a time, whatever processor has called them.
T{ 500 1 0 ' get-pages three start-in-process 500 1 0 ' get-pages four start-in-process three results four results -> }T

\ Those that only read numbers run on the processor that has called them. The process ends here although the first processor does
\ not do anything for it. The services use the numbers of the kernel, which has changed this one since the process began.
: until-stopped ( process -- ) \ without SCHEDULE
  uptime 1000 + begin over process-state @ state-running =  over uptime > and while repeat 2drop ;
: without-help? ( process -- flag )
  alone schedule  dup until-stopped  schedule  process-finished @ 0<>  processor-total 1 = or ;
100 held-number !
1000 1 1 ' many-spread three start-in-process
T{ three without-help? three results -> true 1109000 }T
T{ 10 1 1 ' many-spread three in-process -> 1190 }T
7 held-number !
\ Without the numbers that such a service needs, the error is the same as on the first processor.
0 0 ' too-few three start-in-process
T{ three ' results catch nip 0<> -> true }T
\ expect some error
T{ 10 1 1 ' many-spread three in-process -> 260 }T
\ A word that needs the first processor cannot be one of them.
for-any-processor
\ expect: error: emit only works on the first processor

\ Ctrl-C ends waiting. The process goes on.
0 0 ' endless three start-in-process
cr ." loop" cr three wait-for-process
\ until: loop
\ wait: 0.3
\ press: ctrl-c
\ until: stopped
T{ three process-finished @ -> 0 }T
three end-process

four end-process
