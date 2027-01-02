\ Messages without the first processor. Nearly all requests go to a server that waits for one, and then the process waits
\ for the answer. So its processor goes on with the server, and returns with the answer. The first processor does not notice
\ any of it. It only has to help if something else is the case, such as a server that is busy.
\
\ These words run on the other processors, so they must not cause errors. They return 0 instead, before they have changed
\ anything that matters. The first processor then does the same service, and reports an error if there is one.

\ ---- Asking, and waiting for the answer, on the first processor. The service runs twice: PROCESS-WAITS has the message that it
\ has sent the first time.

: answered? { message | thrown -- flag } \ After an error, the process does not wait any more.
  message ['] settled? catch dup to thrown  if drop 0 caller process-waits !  thrown throw then ;
: still-hopes { message | thrown -- }
  message ['] check-patience catch to thrown  thrown if drop 0 caller process-waits !  thrown throw then ;
: ask-for { address length kind server | message -- address length code }
  caller process-waits @ to message
  message 0= if
    address length kind server true post-for to message  message caller process-waits !  until-answer
  then
  message answered? 0= if message still-hopes until-answer then
  0 caller process-waits !  message caller process-asked !
  message read-answer >r answer r> ;
4 3 ' ask-for service-by ask-server

\ ---- On other processors

: take-numbers? { process n -- flag } process  process process-sp @  process process-numbers  n cells  take-process ;
\ The last number comes first there.
: nth-number ( process n -- address ) cells swap process-numbers + ;
\ Replaces the numbers that the process has given by these
: give-numbers? { process in out | place -- flag }
  process process-sp @ in out - cells + to place
  process place process process-numbers out cells give-process dup if place process process-sp ! then ;
\ Leaves the text of the message and its code for the process
: give-message { process message in | text -- flag }
  process process-mail @ mail-size + to text
  process text message message-text message message-length @ give-process 0= if false exit then
  text process 2 nth-number !  message message-length @ process 1 nth-number !  message message-code @ process 0 nth-number !
  process in 3 give-numbers? ;

\ With the lock: the process waits from now on, and another processor can take it over.
: now-waits { time process -- } true process process-not-yet !  time process process-quiet !  state-waiting process process-state ! ;
\ With the lock: whether this processor, which has the number N, has taken over a process that waits in this service
: take-over? { process word n -- flag }
  process process-state @ state-waiting =  process process-called @ word = and if
    process n processor-tables has-tables?
  else false then
  dup if
    false process process-not-yet !  false process process-quiet !
    uptime process process-since !  n process process-processor !  state-running process process-state !
  then ;

: text-length? ( n -- flag ) 0 mail-size 1+ within ;
: server-entry? ( server -- flag ) ['] nth-server entry-number 0 server-count within ;
: own-message ( process -- message | 0 ) \ the one of the last question, if nobody else has got it since
  dup process-asked @ dup if
    dup message-from @ rot =  over message-state @ message-kept = and  0= if drop 0 then
  else nip then ;
\ Sends it, and goes on with the server if that waits for a message
: send-there { process message server | receiver n next -- next }
  process process-processor @ to n
  take-lock
  server server-process @ to receiver
  receiver if receiver process =  receiver process-state @ state-free = or else true then if free-lock 0 exit then
  receiver message message-to !  process message message-client !  true message message-wanted !  uptime message message-since !
  message-sent message message-state !  message receiver append
  message process process-waits !  uptime 100 + process now-waits
  receiver ['] wait-message n take-over? if receiver to next else receiver stir  nobody to next then
  free-lock  next ;
: answer-there { process message | next -- next } \ It has waited for this one.
  message message-state @ message-answered <> if 0 exit then
  process message 4 give-message 0= if 0 exit then
  message-kept message message-state !  message process process-asked !  0 process process-waits !  process ;
: ask-there { process | message length server -- next }
  process process-waits @ ?dup if process swap answer-there exit then
  process own-message to message  message 0= if 0 exit then
  process 4 take-numbers? 0= if 0 exit then
  process 2 nth-number @ to length  process 0 nth-number @ to server
  length text-length?  server server-entry? and 0= if 0 exit then
  process process 3 nth-number @ message message-text length take-process 0= if 0 exit then
  length message message-length !  process 1 nth-number @ message message-code !
  process message server send-there ;
' ask-there done-there-by

\ ---- The server's side

\ The process that asked has to be there when the server waits again, and that is usually at once. So the first processor leaves it
\ out for a moment, in case that it is awake.
: answer-message-there { process | message client length -- next }
  process process-taken @ to message  message 0= if 0 exit then
  process 3 take-numbers? 0= if 0 exit then
  process 1 nth-number @ to length  length text-length? 0= if 0 exit then
  process process 2 nth-number @ message message-text length take-process 0= if 0 exit then
  take-lock
  message message-wanted @ 0= if free-lock 0 exit then     \ Nobody waits any more.
  length message message-length !  process 0 nth-number @ message message-code !
  message-answered message message-state !  0 process process-taken !
  message message-client @ to client
  client if client process-waits @ message <> if client stir  0 to client then then
  client if
    message process process-answered !  client process-quiet @ if uptime 2 + client process-quiet ! then
  then
  free-lock  client 0= if wake-first then
  process 3 0 give-numbers? drop  process ;

\ With the lock: the process that got the last answer, or 0 if it does not wait for that any more
: last-client { process | message client -- client | 0 }
  process process-answered @ to message  0 process process-answered !
  message 0= if 0 exit then
  message message-client @ to client
  client if client process-waits @ message =  message message-state @ message-answered = and else false then
  if client else 0 then ;
\ The server takes the next message. Without one, this processor returns to the process with the last answer.
: wait-message-there { process | n message client -- next }
  process process-taken @  process process-old-memory @ or if 0 exit then
  process process-processor @ to n
  take-lock
  process last-client to client
  process process-first-message @ 0= if
    true process now-waits
    client if client ['] ask-server n take-over? 0= if client stir  0 to client then then
    free-lock  client if client else nobody then exit
  then
  process take-first to message  message-taken message message-state !  message process process-taken !
  client if client stir then  free-lock
  client if wake-first then
  process message 0 give-message drop  process ;

0 3 ' wait-message-for service-by wait-message      ' wait-message-there done-there-by
3 0 ' answer-message-for service-by answer-message  ' answer-message-there done-there-by

\ A list of blocks that the first processor is changing can only say too early that one is gone. Then it looks again itself.
: shared-by-client? { address bytes process | message -- flag }
  process process-taken @ to message
  message if message message-client @ else 0 then  dup if address bytes rot process shared-with? then ;
: shared-by-sender-there { process -- next }
  process 2 take-numbers? 0= if 0 exit then
  process 1 nth-number @  process 0 nth-number @  process shared-by-client? 0= if 0 exit then
  true process 0 nth-number !  process 2 1 give-numbers? drop  process ;
2 1 ' shared-by-sender-for service-by shared-by-sender?  ' shared-by-sender-there done-there-by

export take-numbers? give-numbers? nth-number shared-by-client?
