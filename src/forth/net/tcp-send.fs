\ TCP: what to send, and when to send it again.

8 constant max-tries                     \ with the times below, this is about a minute or more
5 value connect-tries                    \ about half a minute
200 constant least-patience
60000 constant most-patience
10000 value wait-for-end                 \ how long we wait until the other side ends, too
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
: unsent      ( -- n ) put-end @ send-next @ seq- ;      \ -1 after our end
: all-confirmed? ( -- flag ) \ also our end
  closing @ 0<>  confirmed @ put-end @ seq- 0> and ;

: send-part ( length flags -- ) \ from SEND-NEXT on
  send-next @ over start-segment
  over ip-data segment-header + swap send-next @ send-ring out-of-ring
  flag-end and if 1 else 0 then over + send-next @ swap seq+ send-next !
  send-next @ sent-end @ seq- 0> if send-next @ sent-end !  start-timing then
  segment-header + finish-segment ;

: may-send ( -- n ) \ what both sides and the network have room for
  far-window @ allowed @ min  send-next @ confirmed @ seq- -  0 max ;
\ Small segments are sent only if that is all there is, or if nothing is on its way.
: send-more ( -- flag ) \ whether it sent something
  unsent dup 0< if drop false exit then
  dup may-send min far-size @ min        \ unsent length
  2dup =  dup closing @ and              \ unsent length last? end?
  dup 3 pick or 0= if 2drop 2drop false exit then
  over  3 pick far-size @ = or  send-next @ confirmed @ = or 0= if 2drop 2drop false exit then
  if flag-end else 0 then  swap if flag-push or then  flag-confirm or
  send-part drop true ;

\ The first segment again, without going back for the rest
: fill-gap ( -- )
  false gap? !  false timing !
  send-next @  confirmed @ send-next !  send-more drop
  dup send-next @ seq- 0> if send-next ! else drop then ;

\ The network drops what is too much for it, so after a loss we send less at a time.
: slow-down ( -- ) unconfirmed 2/ far-size @ 2* max careful-from ! ;
: go-back ( -- ) \ sends all again from the first that is not confirmed
  slow-down  far-size @ allowed !
  confirmed @ dup send-next ! repair-end !  0 repeats !  false gap? ! ;

\ If there is no room on the other side, we send one byte now and then. The answer says
\ whether there is some now. Otherwise we would wait forever if that message gets lost.
: ask-for-room ( -- )
  confirmed @ send-next !  1 flag-confirm send-part  confirmed @ send-next ! ;

: too-late ( -- )
  tries @ max-tries >= if no-answer break-off exit then
  1 tries +!  double-patience  false timing !  0 due !
  far-window @ 0=  put-end @ confirmed @ seq- 0> and if ask-for-room else go-back then ;

\ ---- What each connection needs at its turn

: due? ( -- flag ) due @ 0<>  uptime due @ >= and ;
: wait-for-answer ( -- ) uptime patience @ + due ! ;

: send-start ( -- )
  confirmed @ flag-start start-segment
  0 ip-data segment-confirms l!          \ there is nothing yet that we could confirm
  segment-header 4 + 10 lshift flag-start or ip-data segment-flags net-w!
  $02040000 max-segment or ip-data segment-header + net-l!    \ the longest that we take
  segment-header 4 + finish-segment ;
: ask-again ( -- )
  tries @ connect-tries >= if no-answer break-off exit then
  tries @ if double-patience then  1 tries +!
  uptime timed-from !  send-start  wait-for-answer ;

\ When all has arrived there, we wait for the other side to end, but not forever: the program
\ is not interested any more.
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
  \ The program has taken a lot, so the other side can send more.
  free-until window-end @ seq- ring-size 2/ >=  owe-answer @ or if send-answer then
  all-confirmed? if end-connection then ;

: serve ( connection -- )
  alone to tcp  phase @
  dup unused = over ended = or if drop exit then
  room? 0= if drop exit then
  case
    asking of due? if ask-again then endof
    connected of serve-connected endof
    lingering of due? if release-connection then endof
  endcase ;
: serve-connections ( -- ) max-connections 0 do i connection serve loop ;
