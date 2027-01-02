\ Requests from processes to servers that other processors handle without the first one (src/kernel/system/direct.fs). With one
\ processor, the same answers have to come from the services of the kernel.
new
look-inside system-words internals
first-process @ constant before

\ One server answers, and the other one asks that for everything, as the server for files asks the driver of a disk.
: plus-one { text length code -- text length code } text length code 1+ ;
: run-plus ['] plus-one serve-messages ;
server: plus run-plus
: pass-on ( text length code -- text length code ) plus ask-server ;
: run-relay ['] pass-on serve-messages ;
server: relay run-relay

\ Each request has another text and another code, and the answer has to have both.
16 buffer: own-text
: right-answer? { n server -- flag }
  n own-text ! n negate own-text 8 + !
  own-text 16 n server ask-server n 1+ =  swap 16 = and  swap dup @ n =  swap 8 + @ n negate = and and ;
: ask-many { from count server -- wrong } 0  from count bounds do i server right-answer? 0= if 1+ then loop ;
: results ( process -- j*x ) dup wait-for-process finish-process ;
\ Words for processes have to be there before these.
: too-long ( -- ) here 2049 0 plus ask-server 2drop drop ;
: not-there ( -- ) $100000 100 0 plus ask-server 2drop drop ;
: no-server ( -- ) here 0 0 plus 8 + ask-server 2drop drop ;
: both-fine ( xt -- code wrong ) catch  1 10 plus ask-many ;
: endless-asking ( server -- ) 0 begin 1+ 2dup swap right-answer? 0= abort" a wrong answer" again ;
process constant one  process constant two  process constant three  process constant four

T{ 1 10 plus ask-many 1 10 relay ask-many -> 0 0 }T
T{ 1 1000 plus 3 1 ' ask-many one in-process -> 0 }T
T{ 1 1000 plus 3 1 ' ask-many one start-in-process one results -> 0 }T

\ The process ends here although the first processor does nothing for it. The requests before have started the servers.
: until-stopped ( process -- ) \ without SCHEDULE
  uptime 15000 + begin over process-state @ state-stopped <>  over uptime > and while repeat 2drop ;
: without-help? ( process -- flag ) \ It can need help with the first request.
  alone { process }
  uptime 20 + begin schedule uptime over > until drop
  process until-stopped  schedule  process process-finished @ 0<>  processor-total 1 = or ;
T{ 1 20000 plus 3 1 ' ask-many one start-in-process one without-help? one results -> true 0 }T
T{ 1 20000 relay 3 1 ' ask-many one start-in-process one without-help? one results -> true 0 }T

\ Several processes ask at the same time, also the kernel. Each gets its own answers.
: start-many { from server process -- } from 3000 server 3 1 ['] ask-many process start-in-process ;
: all-right? ( -- flag )
  10000 plus one start-many  20000 relay two start-many  30000 plus three start-many  40000 relay four start-many
  50000 1000 relay ask-many  one results + two results + three results + four results + 0= ;
T{ all-right? all-right? -> true true }T

\ A text that is too long, or that the process does not have, causes the same errors as in the kernel. The process can go on.
1 10 plus 3 1 ' ask-many one in-process drop
T{ ' too-long 1 2 ' both-fine one in-process swap 0<> -> 0 true }T
\ expect: error: that text is too long
T{ ' not-there 1 2 ' both-fine one in-process swap 0<> -> 0 true }T
\ expect: error: the process has no such memory
T{ ' no-server 1 2 ' both-fine one in-process swap 0<> -> 0 true }T
\ expect: error: that is no server

\ Processes that end at any moment, as a client and as a server, leave nothing behind. The others get answers or an error.
: for-a-moment ( n -- ) cycles + begin help-processes cycles over > until drop ;
: end-client { n | victim -- }
  process to victim
  relay 1 0 ['] endless-asking victim start-in-process  n 20000 * for-a-moment  victim end-process ;
: end-clients ( -- ) 60 0 do i end-client loop ;
T{ end-clients 1 100 relay ask-many -> 0 }T
\ If a server ends, the client gets an error and never a wrong answer. If it does not wait at that moment, its next request starts
\ the server again, and it goes on.
: wrong-answer? ( -- flag ) last-error s" a wrong answer" text= ;
: end-server { n -- wrong? }
  relay 1 0 ['] endless-asking one start-in-process  n 20000 * for-a-moment
  n 1 and if relay else plus then stop-server  2000000 for-a-moment
  one process-finished @ 0= if one stop-run then
  one ['] results catch if drop then  wrong-answer? ;
: end-servers ( -- wrong ) 0 60 0 do i end-server if 1+ then loop ;
T{ end-servers 1 100 relay ask-many -> 0 0 }T
\ allow: error: the server has ended
: messages-left ( -- n ) 0 ['] nth-message room-of 0 do i nth-message message-state @ dup message-free <> swap message-kept <> and if 1+ then loop ;
plus stop-server relay stop-server  one end-process two end-process three end-process four end-process
T{ messages-left first-process @ before = -> 0 true }T
