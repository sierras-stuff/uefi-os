\ The page viewer: what the kernel does for it. Its window has a process, which cannot wait for the
\ network. So it leaves a request here, and a task of the kernel connects to the server, sends the
\ text, and collects the answer. The process looks in each frame whether that is there.
\
\ The kernel does not look into the answer. Whatever a server sends is only read in the process.

262144 constant answer-room              \ the longest answer
64 constant answer-end                   \ zeros behind it, so that looking for the end of something can
                                         \ go a little too far
answer-room answer-end + constant answer-bytes
15000 constant server-patience           \ in ms, without anything new
1200 constant max-request

0 enum: request-free request-new request-running request-done request-failed
-1 constant nobody
structure
  cell: request-state
  cell: request-owner                    \ the process, or 0 for the kernel, or NOBODY
  cell: request-port
  cell: request-answer                   \ memory of ANSWER-BYTES, or 0
  cell: request-length                   \ of the answer
  cell: request-cut                      \ whether there was more
  256 bytes: request-host
  72 bytes: request-problem
  cell: request-size
  max-request bytes: request-text
end-structure request-bytes
4 constant max-requests                  \ one for the window, and others may not have ended yet
max-requests request-bytes table: nth-request

: abandoned? ( request -- flag ) \ whether nobody wants the answer
  request-owner @ dup if process-exists? 0= then ;
: free-request ( request -- )
  dup request-answer @ ?dup if answer-bytes free-file then  request-bytes erase ;
: ended? ( request -- flag ) request-state @ dup request-done = swap request-failed = or ;
: request-of { owner -- request | 0 }
  max-requests 0 do
    i nth-request dup request-state @ 0<>  over request-owner @ owner = and if exit then drop
  loop 0 ;
\ One that a task still works on is freed by that.
: drop-request ( owner -- )
  alone request-of ?dup if
    dup ended? if free-request else nobody swap request-owner ! then
  then ;

\ ---- The task

: keep-part { text length request | room -- }
  answer-room request request-length @ - to room
  length room > if true request request-cut ! then  length room min to length
  text  request request-answer @ request request-length @ +  length move
  length request request-length +! ;
: receive-answer { connection request | since -- }
  request request-text request request-size @ connection send-tcp
  uptime to since                        \ when something came
  begin
    request abandoned? if exit then
    200 connection receive-tcp if
      dup 0= if 2drop exit then
      request keep-part  uptime to since
    else uptime since - server-patience > abort" the server does not answer" then
  request request-cut @ until ;
: fetch-answer { request | connection -- }
  answer-bytes file-pages pages dup 0= abort" there is not enough memory"  request request-answer !
  request request-host count find-address  request request-port @  open-tcp to connection
  connection request ['] receive-answer catch  connection close-tcp  throw ;
: next-request ( -- request | 0 )
  alone max-requests 0 do
    i nth-request dup request-state @ request-new = if
      request-running over request-state !  unloop exit
    then drop
  loop 0 ;
: end-request ( state request -- )
  alone { state request }
  state request request-state !
  request abandoned? if request free-request then
  frames-due 1 max to frames-due ;       \ so that the window looks again
: note-problem { request -- }
  last-error dup 0= if 2drop s" the page did not arrive" then
  64 min request request-problem place-text ;
: request-task { | request -- }
  next-request to request  request 0= if exit then
  request ['] fetch-answer catch if
    drop request note-problem  request-failed
  else request-done then  request end-request ;

\ ---- What a process can ask for. It has one request at a time, and a new one replaces the last.

: free-place ( -- request )
  max-requests 0 do
    i nth-request  dup ended? over abandoned? and if dup free-request then
    dup request-state @ request-free = if unloop exit then drop
  loop true abort" too many pages are still loading" ;
: request-for ( host length port text size owner -- )
  alone { host length port text size owner | new }
  length 1 256 within 0= abort" that address is too long"
  size max-request > abort" that address is too long"
  owner drop-request  free-place to new
  host length new request-host place-text  port new request-port !
  text new request-text size move  size new request-size !
  owner new request-owner !  request-new new request-state !
  ['] request-task start-task drop ;
: start-request ( host length port request length -- ) 0 request-for ;
: start-request-for { host length port text size -- }
  host length borrow  port  text size borrow  caller request-for ;
5 0 ' start-request-for service-by start-request

: stop-request ( -- ) 0 drop-request ;
: stop-request-for ( -- ) caller drop-request ;
0 0 ' stop-request-for service-by stop-request

: ready? ( owner -- flag ) request-of dup if ended? then ;
: answer-ready? ( -- flag ) 0 ready? ;
: answer-ready-for ( -- flag ) caller ready? ;
0 1 ' answer-ready-for service-by answer-ready?

\ The error, or an empty text if there was none
: problem-of ( owner -- text length ) request-of dup if request-problem count else 0 then ;
: answer-problem ( -- text length ) 0 problem-of ;
: answer-problem-for ( -- text length ) caller problem-of answer ;
0 2 ' answer-problem-for service-by answer-problem

\ The answer, which the process has to give back with FREE-ANSWER, and whether there was more of it
: finished-request ( owner -- request )
  request-of dup if dup ended? else false then 0= abort" there is no answer yet" ;
: take-with { owner xt | request -- text length cut? }
  owner finished-request to request
  request request-answer @ request request-length @ +  answer-end erase
  request request-answer @  request request-length @ answer-end +  xt execute answer-end -
  request request-cut @  owner drop-request ;
: take-answer ( -- text length cut? ) alone 0 ['] keep-text take-with ;
: take-answer-for ( -- text length cut? ) caller ['] lend take-with ;
0 3 ' take-answer-for service-by take-answer
: free-answer ( text length -- ) answer-end + free-file ;
