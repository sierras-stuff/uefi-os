\ Servers: processes that others can ask, and that can use devices. This is about their messages, the
\ memory that they share, ports and interrupts, and what happens when one of them fails.
new
look-inside system-words internals driver-words internals
first-process @ constant before

\ A server gets a text and a code, and answers with both.
variable server-runs  0 server-runs !
: reply { text length code -- text length code }
  1 server-runs +!
  code 1 = if s" one" 11 exit then
  code 2 = if 1000 throw then
  code 3 = if 1 0 / drop then
  code 4 = if here 0 server-runs @ exit then
  code 5 = if 100 ms then
  code 6 = if -28 throw then
  code 7 = if begin again then
  text length code 100 + ;
: run-echo ['] reply serve-messages ;
server: echo run-echo
: ask-echo ( code -- code ) >r here 0 r> echo ask-server nip nip ;
create long 3000 allot  long 3000 char x fill
\ Runs a word in a new process, as an older one would not know it.
: in-user ( i*x in out xt -- j*x )
  process >r r@ ['] in-process catch  r> end-process throw ;

\ The kernel and processes ask it with the same words. The text can have up to 2048 bytes.
T{ s" hello" 10 echo ask-server 110 = -rot s" hello" text= -> true true }T
T{ s" hello" 1 echo ask-server 11 = -rot s" one" text= -> true true }T
T{ long 2048 10 echo ask-server drop long 2048 text= -> true }T
: ask-there s" from there" 8 echo ask-server cr . type cr ;
0 0 ' ask-there in-user
\ expect: 108 from there
T{ 10 1 1 ' ask-echo in-user -> 110 }T
long 2049 1 echo ask-server
\ expect: error: that message is too long

\ An error is one of whoever has asked. The server goes on, and still knows what it has counted.
T{ 2 ' ask-echo catch nip -> 1000 }T
: caught-there 2 ['] ask-echo catch nip ;
T{ 0 1 ' caught-there in-user -> 1000 }T
3 ask-echo
\ expect: error: divide error
\ It cannot pretend that Ctrl-C was pressed.
T{ 6 ' ask-echo catch nip -> -1 }T
T{ 4 ask-echo 4 ask-echo swap - -> 1 }T
T{ server-runs @ -> 0 }T

\ It can sleep. Several processes can wait for it, and get their own answers.
: results ( process -- j*x ) dup wait-for-process finish-process ;
T{ uptime 5 ask-echo uptime rot - 100 150 within -> 105 true }T
: many ( n -- wrong ) 0 swap 300 0 do dup i + 10 + dup ask-echo 100 - <> if swap 1+ swap then loop drop ;
process constant one  process constant two
T{ 1000 1 1 ' many one start-in-process 2000 1 1 ' many two start-in-process 3000 many one results two results -> 0 0 0 }T

\ TELL-SERVER does not wait. The messages arrive in their order. If many are unread, a process waits.
: tell-many ( n -- ) 0 ?do here 0 10 echo tell-server loop ;
T{ 4 ask-echo 100 1 0 ' tell-many in-user 4 ask-echo swap - -> 101 }T
\ The kernel can send any number without waiting.
: tell-at-once alone tell-many ;
T{ 4 ask-echo 100 tell-at-once 4 ask-echo swap - -> 101 }T
\ They also arrive while nothing asks for them.
T{ 200 ms echo server-process @ process-first-message @ -> 0 }T

\ One that has ended is started again. Whoever was waiting gets an error.
0 0 ' ask-there one start-in-process one results
\ expect: 108 from there
: run-both ( ms -- ) uptime + begin schedule-here dup uptime < until drop ;
5 1 1 ' ask-echo one start-in-process 40 run-both echo stop-server one results
\ expect: error: the server has ended
T{ 4 ask-echo -> 1 }T
\ One that hangs is ended.
200 to answer-patience
7 ask-echo
\ expect: error: the server does not answer
5000 to answer-patience
T{ 4 ask-echo -> 1 }T
\ Ctrl-C ends waiting.
cr ." waiting" cr 7 ask-echo
\ until: waiting
\ wait: 0.3
\ press: ctrl-c
\ until: stopped
echo stop-server
T{ 10 ask-echo -> 110 }T
\ It is never for a server, although most of the time goes into looking whether that can go on.
: only-schedule begin schedule again ;
echo server-process @ constant same-one
cr ." looking" cr only-schedule
\ until: looking
\ wait: 0.2
\ press: ctrl-c
\ until: stopped
T{ echo server-process @ same-one = same-one alive? -> true true }T
: ends cr s" ends" type cr ;
server: short-lived ends
here 0 1 short-lived ask-server
\ expect: ends
\ expect: error: the server has ended
\ No message is left over.
: messages-left ( -- n ) 0 ['] nth-message room-of 0 do i nth-message message-state @ dup message-free <> swap message-kept <> and if 1+ then loop ;
T{ messages-left -> 0 }T

\ What others give as a server or a message is checked.
here 0 1 12345 ask-server
\ expect: error: that is no server
here 0 1 echo 8 + ask-server
\ expect: error: that is no server
: false-message 0 nth-message 8 + await-answer 2drop drop ;
0 0 ' false-message in-user
\ expect: error: there is no such message
: no-server wait-message 2drop drop ;
0 0 ' no-server in-user
\ expect: error: this process is not a server
no-server
\ expect: error: only a server gets messages

\ Shared memory has the same address on both sides, and the kernel can use it, too.
: add-up { text length code -- text length code } 0 code 4096 bounds do i c@ + loop here 0 rot  7 code c! ;
: run-adder ['] add-up serve-messages ;
server: adder run-adder
: use-shared ( -- sum seven )
  1 adder share-pages { block } block 4096 2 fill
  here 0 block adder ask-server nip nip block c@  block unshare-memory ;
T{ use-shared -> 8192 7 }T
T{ 0 2 ' use-shared in-user -> 8192 7 }T
\ It is gone when the process that made it has ended and the server has looked for its next message.
: shared-count ( -- n ) 0 ['] nth-shared room-of 0 do i nth-shared shared-address @ if 1+ then loop ;
shared-count constant shared-before      \ for the driver of the disks
: only-share 2 adder share-pages drop ;
\ ALONE keeps out the task that lets servers go on, as this server would look too early.
: count-after-end ( -- n ) alone 0 0 ['] only-share in-user shared-count shared-before - ;
T{ count-after-end -> 1 }T
T{ here 0 here adder ask-server 2drop drop  here 0 here adder ask-server 2drop drop  shared-count shared-before - -> 0 }T
here unshare-memory
\ expect: error: that memory is not shared
pages-free 1+ adder share-pages
\ expect: error: there is not enough memory
\ There can be any number of blocks.
: share-many { n -- } n 0 do 1 adder share-pages loop  n 0 do unshare-memory loop ;
: ask-often ( n -- ) 0 do here 0 here adder ask-server 2drop drop loop ;
T{ 300 share-many  4 ask-often  shared-count shared-before - -> 0 }T

\ A driver: the clock that runs while the computer is off causes 1024 interrupts per second. Nobody
\ else can use its ports.
: clock@ ( register -- n ) $70 port-c! $71 port-c@ ;
: clock! ( n register -- ) $70 port-c! $71 port-c! ;
variable ticks
: more-ticks ( n -- ) ticks +!  $0c clock@ drop ;
: ticks-reply { text length code -- text length code }
  code 1 = if $0b clock@ $40 or $0b clock! $0c clock@ drop then
  code 2 = if $0b clock@ $40 invert and $0b clock! then
  code 3 = if $80 port-c@ drop then
  code 4 = if $fec00000 l@ drop then
  here 0 ticks @ ;
: run-ticker begin wait-event ?dup if more-ticks then message? if ['] ticks-reply serve-message then again ;
\ A server can have any number of ranges of ports.
: more-ports 20 0 do $84 1 uses-ports loop ;
server: ticker run-ticker  more-ports  $70 2 uses-ports  8 uses-interrupt  $fec00000 4096 uses-device
: ticks-now ( code -- n ) >r here 0 r> ticker ask-server nip nip ;
T{ 0 ticks-now 1 ticks-now -> 0 0 }T
T{ 300 ms 0 ticks-now 100 > -> true }T
\ A task sees to it that the driver also runs while nothing asks it.
T{ ticker watch-server  100 ms 8 irqs-pending 50 < -> true }T
T{ 2 ticks-now drop 20 ms 0 ticks-now 50 ms 0 ticks-now = -> true }T
3 ticks-now
\ expect: error: that is not allowed in user mode
T{ 4 ticks-now 0> -> true }T
: use-clock 11 clock@ drop ;
0 0 ' use-clock in-user
\ expect: error: that is not allowed in user mode

\ Processes that wait are left out until there is something for them: a server without interrupts or messages, and one that sleeps.
: left-out? ( process -- flag ) dup process-state @ state-waiting =  swap process-quiet @ 0<> and ;
: sleep-long 10000 ms ;
process constant sleeper  0 0 ' sleep-long sleeper start-in-process
T{ 2 ticks-now drop 50 ms ticker server-process @ left-out? echo server-process @ left-out? sleeper left-out? -> true true true }T
sleeper end-process

\ With a line that is level-triggered, no other interrupt comes until the driver has looked. Here, it is
\ stopped before that, and nothing is left on.
T{ 8 irq-line line-route @ level-triggered and -> 0 }T
level-triggered 8 irq-line line-route +!  0 8 set-line
T{ 1 ticks-now drop 100 ms 0 ticks-now 0 ticks-now <= 2 ticks-now 20 > -> true true }T
ticker stop-server
T{ 8 cells irq-words + @ ' ignore-irq = -> true }T

\ A server cannot ask itself. The word for its name comes later, so it gets the address as the code.
: ask-myself { text length code -- text length code } text length 1 code ask-server ;
: run-confused ['] ask-myself serve-messages ;
server: confused run-confused
here 0 confused confused ask-server
\ expect: error: a server cannot ask itself

echo stop-server  adder stop-server  confused stop-server  short-lived stop-server  one end-process  two end-process
T{ first-process @ before = messages-left shared-count shared-before - -> true 0 0 }T
