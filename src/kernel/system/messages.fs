\ Messages: how processes and the kernel talk to servers. A message has a text of up to 2048 bytes and a
\ code, which says what it is about, and so does its answer. The kernel keeps the texts in memory that only
\ it can reach, so nobody can change one on its way.
\
\ The words for others are ASK-SERVER and TELL-SERVER, in common/system/servers.fs.

0 enum: message-free message-sent message-taken message-answered message-refused message-kept
structure
  cell: message-state
  cell: message-from                     \ a process, or a task of the kernel, or 0
  cell: message-client                   \ the same if it is a process, and otherwise 0
  cell: message-to                       \ a process, or 0 once that has ended
  cell: message-code                     \ later that of the answer, or an error
  cell: message-length
  cell: message-next                     \ the next one that the server has not read yet, or 0
  cell: message-since                    \ when it was sent
  cell: message-wanted                   \ whether somebody waits for an answer
  cell: message-page                     \ for the text, or 0. It stays for the next message.
end-structure message-bytes
32 message-bytes table: nth-message  stays-in-kernel
: message-text ( message -- address ) message-page @ ;
0 value message-count                    \ how many the kernel has sent, for tests
8 constant waiting-after                 \ A process that has sent so many that nobody has read has to wait.

: free-message ( message -- ) message-free swap message-state ! ;
\ Each server has a list of those that it has not read yet. The states and these lists need the lock (schedule.fs), as other
\ processors change them, too (direct.fs).
: append { message receiver -- }
  0 message message-next !
  receiver process-last-message @ ?dup if message swap message-next ! else message receiver process-first-message ! then
  message receiver process-last-message ! ;
: take-first { receiver | message -- message } \ There is one.
  receiver process-first-message @ to message
  message message-next @ dup receiver process-first-message !  0= if 0 receiver process-last-message ! then  message ;
: unlink { message receiver | place last -- } \ one that nobody has read, wherever it is
  receiver process-first-message to place
  begin place @ message <> while  place @ to last  last message-next to place  repeat
  message message-next @ dup place !  0= if last receiver process-last-message ! then ;
: unread-from { sender -- n }
  0 ['] nth-message room-of 0 do
    i nth-message dup message-state @ message-sent =  swap message-from @ sender = and if 1+ then
  loop ;

\ Nobody waits for the answer any more. If the server is working on it, its answer frees the message. One
\ that has ended will not answer.
: forget-message ( message -- )
  alone take-lock { message }
  message message-state @ message-sent =  message message-to @ 0<> and if message message message-to @ unlink then
  message message-state @ message-taken =  message message-to @ 0<> and
  if false message message-wanted ! else message free-message then  free-lock ;
: free-place ( -- message | 0 )
  ['] nth-message room-of 0 do i nth-message dup message-state @ message-free = if unloop exit then drop loop 0 ;
\ Those of tasks that were stopped while they waited, or after they read the answer
: free-lost ( -- )
  ['] nth-message room-of 0 do
    i nth-message dup message-from @ dup process-exists? swap task-exists? or
    if drop else forget-message then
  loop ;
\ The answer that a task has read stays until it sends the next message.
: free-read { sender -- }
  ['] nth-message room-of 0 do
    i nth-message dup message-state @ message-kept =  over message-from @ sender = and
    if free-message else drop then
  loop ;

\ One with a page, or 0 without memory for that
: new-message ( -- message | 0 )
  free-place  dup 0= if drop free-lost free-place then
  dup 0= if drop ['] nth-message another-entry then { message }
  message message-page @ 0= if 1 pages message message-page ! then
  message message-page @ if message else 0 then ;

\ ---- Sending. This returns 0 if there is no room for now.

\ The words that call this are ALONE.
: post { text length kind server wanted sender | message -- message | 0 }
  length 0 mail-size 1+ within 0= abort" that message is too long"
  server start-server
  server server-process @ sender = abort" a server cannot ask itself"
  sender free-read
  sender process-exists? if sender unread-from waiting-after = if 0 exit then then
  new-message to message  message 0= if 0 exit then
  sender message message-from !  sender process-exists? if sender else 0 then message message-client !
  server server-process @ message message-to !
  kind message message-code !  wanted message message-wanted !
  text message message-text length move  length message message-length !
  uptime message message-since !  1 +to message-count
  take-lock  message-sent message message-state !  message server server-process @ append  server server-process @ stir  free-lock
  message ;

\ Whether the answer is there. A server that has ended does not give any.
: settled? ( message -- flag )
  dup message-state @ dup message-answered = swap message-refused = or if drop true exit then
  dup message-to @ alive? if drop false exit then
  free-message  true abort" the server has ended" ;
: read-answer ( message -- text length code ) \ or the error that the server had
  dup message-state @ message-refused = if dup free-message message-code @ throw then
  message-kept over message-state !
  dup message-text over message-length @ rot message-code @ ;

\ Whoever asks would wait forever for a server that hangs, so there is a limit. One that uses a disk still
\ works. One that is in a service at this moment cannot be ended.
5000 value answer-patience
: check-patience { message | process -- }
  message message-to @ to process
  message message-since @  process process-server @ dup if server-worked @ then  max
  uptime swap - answer-patience > 0=  process process-state @ state-held = or if exit then
  process end-process  message free-message  true abort" the server does not answer" ;

\ In the kernel. The text of the answer stays until the next message of this task.
: await { message -- }
  begin message settled? 0= while  message check-patience  help-servers  repeat ;
: await-answer ( message -- text length code )
  dup ['] await catch ?dup if nip swap forget-message throw then read-answer ;

\ A message without an answer has to reach the server also while nothing else calls SCHEDULE, and so
\ does an interrupt. This task sees to that. It starts when the first server needs it.
0 value server-task
: server-busy? { server | process -- flag }
  server server-process @ to process
  process alive? 0= if false exit then
  process process-state @ state-waiting <> if true exit then
  server server-pending  server wake-due? or  server server-changes? or if true exit then
  server server-event @ ?dup if execute if true exit then then
  process process-first-message @ 0<> ;
: servers-busy? ( -- flag )
  alone false server-count 0 ?do i nth-server server-busy? or loop ;

\ Starts a server that it watches again after an error, but not forever. One that has ended without an
\ error had nothing to do, as if its device does not exist.
5 constant max-failures  1000 constant retry-after       \ in ms
: note-end { server | process -- }
  server server-process @ to process
  process ['] finish-process catch 0= if false server server-watched ! exit then  drop
  process end-process ;
\ Others start again when somebody needs them. Until then, they keep no device and no memory that others wait for.
: revive { server -- }
  server server-process @ alive? if exit then
  server server-watched @ 0= if server server-process @ ?dup if end-process then exit then
  server server-process @ if server note-end then
  server server-watched @ 0=  server server-process @ or if exit then
  server server-retry @ 0= if
    1 server server-failures +!  uptime retry-after + server server-retry !
    server server-failures @ max-failures > if false server server-watched ! then  exit
  then
  uptime server server-retry @ < if exit then
  0 server server-retry !  server start-server ;
: revive-servers ( -- ) alone server-count 0 ?do i nth-server revive loop ;
\ A server usually needs several steps for one interrupt, which should not have to wait for a turn each.
\ One that hangs would never be done, so there is a limit.
: attend-servers ( -- )
  begin
    revive-servers
    30 0 do servers-busy? 0= if leave then schedule-here loop
    wait-turn
  again ;
: need-server-task ( -- )
  server-task dup if task-exists? then 0= if ['] attend-servers start-task to server-task then ;
: watch-server ( server -- ) \ starts one that gets interrupts, and keeps attending to it
  dup start-server  true over server-watched !  0 over server-failures !  0 swap server-retry !
  need-server-task ;

\ While the kernel waits, it works for servers. If the stack overflowed then, a server would get the error.
16384 constant stack-for-servers
code kernel-sp ( -- address )
  mov rax, rsp
  dpush rax
  ret
end-code
: check-kernel-stack ( -- )
  need-stacks
  kernel-sp this-task task-kernel-guard @ 4096 + - stack-for-servers < abort" kernel stack overflow" ;

: post-message ( text length code server wanted? -- message )
  alone check-kernel-stack  dup 0= if need-server-task then
  this-task post dup 0= abort" there is not enough memory for a message" ;

\ ---- For processes. Each waits for one answer at a time. When it asks again, for example after
\ Ctrl-C, the old message is of no use.

: forget-asked { process | message -- }
  ['] nth-message room-of 0 do
    i nth-message to message
    message message-from @ process =  message message-state @ message-free <> and
    message message-wanted @ and if message forget-message then
  loop ;
: post-for ( address length code server wanted? -- message )
  { address length kind server wanted }
  wanted if caller forget-asked then
  address length check-mail borrow  kind server wanted caller post
  dup 0= if drop not-yet then ;
: check-message { message -- message }
  message ['] nth-message entry-number 0< 0= if message message-from @ caller =  message message-state @ message-free <> and else false then
  0= abort" there is no such message"  message ;
\ END-MESSAGE or the end of the server ends this. The time is for CHECK-PATIENCE.
: until-answer ( -- ) uptime 100 + caller process-quiet !  not-yet ;
: await-answer-for ( message -- address length code )
  check-message dup settled? 0= if check-patience until-answer then
  dup >r read-answer >r answer r>  r> free-message ;
5 1 ' post-for service-by post-message
1 3 ' await-answer-for service-by await-answer

\ ---- For servers

: wait-message ( -- text length code ) true abort" only a server gets messages" ;
: message? ( -- flag ) wait-message ;
: answer-message ( text length code -- ) wait-message ;
: refuse-message ( code -- ) wait-message ;

: stir-sender ( message -- ) message-client @ ?dup if stir then ;
: end-message { state message -- } \ if somebody still waits for the answer
  take-lock
  0 caller process-taken !  message stir-sender
  message message-wanted @ if state message message-state ! else message free-message then  free-lock ;
\ 0 would be no error, and the kernel uses some of the negative numbers for itself.
: refuse { error message -- }
  error 0> 0= if -1 to error then
  error message message-code !  message-refused message end-message ;
: taken-message ( -- message | 0 ) caller process-taken @ ;
: message?-for ( -- flag ) caller-server drop  caller process-first-message @ 0<> ;
\ The text stays until the next service that returns one.
: wait-message-for ( -- address length code )
  caller-server drop  caller drop-old
  taken-message ?dup if -1 swap refuse then              \ it has not answered the last one
  caller process-first-message @ 0= if true caller process-quiet !  not-yet then
  take-lock  caller take-first  message-taken over message-state !  dup caller process-taken !  free-lock
  dup message-text over message-length @ answer  rot message-code @ ;
: current-message ( -- message ) taken-message dup 0= abort" there is no message to answer" ;
: answer-message-for ( address length code -- )
  current-message { address length kind message }
  address length check-mail borrow  dup message message-length !  message message-text swap move
  kind message message-code !  message-answered message end-message ;
: refuse-message-for ( code -- ) current-message refuse ;
0 1 ' message?-for service-by message?
1 0 ' refuse-message-for service-by refuse-message

\ Who has sent the message: 0 for the kernel, or the number of a process, or -1 if that has ended. A server
\ that keeps something for others can ask whether that process still exists.
: message-sender ( -- n ) wait-message ;
: sender-exists? ( n -- flag ) wait-message ;
: message-sender-for ( -- n )
  current-message message-from @ dup 0= if drop -1 exit then
  dup process-exists? if process-number @ else drop 0 then ;
: sender-exists-for ( n -- flag )
  first-process @ begin dup while 2dup process-number @ = if 2drop true exit then process-next @ repeat
  nip ;
\ A server that uses an address from a message has to ask this first. It could be memory of another
\ process, or of the server itself.
: shared-by-sender? ( address bytes -- flag ) wait-message ;
: shared-by-sender-for ( address bytes -- flag )
  current-message message-from @ dup 0= if drop 2drop false exit then
  dup process-exists? 0= if drop for-kernel then  caller shared-with? ;
0 1 ' message-sender-for service-by message-sender
1 1 ' sender-exists-for service-by sender-exists?

\ Waits for either: an interrupt, or a message, and then returns 0
: wait-event ( -- interrupts ) wait-interrupt ;
: wait-event-for ( -- n )
  interrupted-server dup server-pending if take-all exit then
  message?-for if drop 0 exit then  caller drop-old  allow-all until-interrupt ;
0 1 ' wait-event-for service-by wait-event

: drop-messages ( process -- ) \ of a process that ends
  alone { process | message }
  ['] nth-message room-of 0 do
    i nth-message to message
    message message-state @ message-free <> if
      message message-from @ process = if
        message message-wanted @ if message forget-message then  0 message message-from !  0 message message-client !
      then
      message message-to @ process = if
        take-lock  0 message message-to !  message stir-sender
        message message-wanted @ 0= if message free-message then  free-lock
      then
    then
  loop ;
' drop-messages when-process-ends

export post-message await-answer message-sender sender-exists? shared-by-sender?
export wait-message message? answer-message refuse-message wait-event
export watch-server
