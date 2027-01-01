\ TCP: what to send, and when to send it again.

8 constant max-tries                     \ with the times below, this is about a minute or more
5 value connect-tries                    \ about half a minute
200 constant least-patience
60000 constant most-patience
10000 value wait-for-end                 \ how long to wait until the other side ends, too
5000 constant wait-after-end

\ ---- How long an answer may take: the usual time, and more if that varies.

: measured ( ms -- )
  usual-time @ 0= if  dup 8 * 1 max usual-time !  2* usual-change !  exit then
  usual-time @ 8 / -  dup usual-time +!  abs usual-change @ 4 / - usual-change +! ;
: new-patience ( -- )
  usual-time @ ?dup if 8 / usual-change @ + least-patience max most-patience min else 1000 then
  patience ! ;
: start-timing ( -- )
  timing @ if exit then  send-next @ timed !  uptime timed-from !  true timing ! ;
: double-patience ( -- ) patience @ 2* most-patience min patience ! ;

\ ---- Data

: unconfirmed ( -- n ) sent-end @ confirmed @ seq- ;
: unsent      ( -- n ) put-end @ send-next @ seq- ;      \ -1 after the end
: all-confirmed? ( -- flag ) \ also the end
  closing @ 0<>  confirmed @ put-end @ seq- 0> and ;

: send-part { length flags -- } \ from SEND-NEXT on
  send-next @ flags start-usual
  put-place length send-next @ send-ring out-of-ring  length +to put-place
  send-next @ length seq+  flags flag-end and if 1 seq+ then  send-next !
  send-next @ sent-end @ seq- 0> if send-next @ sent-end !  start-timing then
  finish-segment ;

: may-send ( -- n ) \ what both sides and the network have room for
  far-window @ allowed @ min  send-next @ confirmed @ seq- -  0 max ;
\ Small segments are sent only if that is all there is, or if nothing is on its way.
: send-more ( -- flag ) \ whether it sent something
  unsent { left | length last? flags }
  left 0< if false exit then
  left may-send min far-size @ min to length
  length left = to last?
  last? closing @ and if flag-end to flags then
  length flags or 0= if false exit then
  last?  length far-size @ = or  send-next @ confirmed @ = or 0= if false exit then
  length  last? if flags flag-push or else flags then  send-part true ;

\ The first segment again, without going back for the rest
: fill-gap ( -- )
  false gap? !  false timing !
  send-next @  confirmed @ send-next !  send-more drop
  dup send-next @ seq- 0> if send-next ! else drop then ;

\ The network drops what is too much for it, so after a loss the OS sends less at a time.
: slow-down ( -- ) unconfirmed 2/ far-size @ 2* max careful-from ! ;
: go-back ( -- ) \ sends all again from the first that is not confirmed
  slow-down  far-size @ allowed !
  confirmed @ dup send-next ! repair-end !  0 repeats !  false gap? ! ;

\ If there is no room on the other side, the OS sends one byte at intervals. The answer says
\ whether there is some now. Otherwise it would wait forever if that message gets lost.
: ask-for-room ( -- )
  confirmed @ send-next !  1 0 send-part  confirmed @ send-next ! ;

: too-late ( -- )
  tries @ max-tries >= if no-answer break-off exit then
  1 tries +!  double-patience  false timing !  0 due !
  far-window @ 0=  put-end @ confirmed @ seq- 0> and if ask-for-room else go-back then ;

\ ---- What each connection needs at its turn

: due? ( -- flag ) due @ 0<>  uptime due @ >= and ;
: wait-for-answer ( -- ) uptime patience @ + due ! ;

: send-start ( -- )
  \ There is nothing yet that could be confirmed. The option is the longest that the OS takes.
  confirmed @ 0 segment-header 4 + flag-start start-segment
  2 put-c 4 put-c max-segment put-w  finish-segment ;
: ask-again ( -- )
  tries @ connect-tries >= if no-answer break-off exit then
  tries @ if double-patience then  1 tries +!
  uptime timed-from !  send-start  wait-for-answer ;

\ When all has arrived there, the OS waits for the other side to end, but only for a limited time,
\ as the program has closed the connection.
: end-connection ( -- )
  finished-at @ 0= if uptime finished-at ! then
  they-ended @ if free-rings  lingering phase !  uptime wait-after-end + due !  exit then
  uptime finished-at @ - wait-for-end > if send-reset release-connection then ;

: serve-connected ( -- )
  due? if too-late  phase @ connected <> if exit then then
  gap? @ if fill-gap then
  begin room? if send-more else false then while repeat
  unconfirmed 0>  put-end @ confirmed @ seq- 0> or if
    due @ 0= if wait-for-answer then
  else 0 due ! then
  \ The program has read much of the text, so the other side can send more.
  free-until window-end @ seq- ring-size 2/ >=  owe-answer @ or if send-answer then
  all-confirmed? if end-connection then ;

: serve ( connection -- )
  to tcp  phase @
  dup unused = over ended = or if drop exit then
  room? 0= if drop exit then
  case
    asking of due? if ask-again then endof
    connected of serve-connected endof
    lingering of due? if release-connection then endof
  endcase ;
: serve-connections ( -- ) ['] connection room-of 0 do i connection serve loop ;
