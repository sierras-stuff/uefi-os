\ TCP: what arrives. All of this runs in the task of the network, as part of its word with ALONE.

0 value in-flags                         \ of the segment that has arrived
0 value in-number  0 value in-confirms
0 value in-text  0 value in-size
: flag? ( flag -- flag ) in-flags and 0<> ;

: open-segment ( -- flag )
  { | flags size }
  in-length segment-header <  to-address our-address <> or if false exit then
  in-packet in-data in-length protocol-tcp data-sum if false exit then
  in-data segment-flags net-w@ to flags
  flags 63 and to in-flags  flags 12 rshift 4 * to size
  size segment-header <  size in-length > or if false exit then
  in-data size + to in-text  in-length size - to in-size
  in-data segment-number net-l@ to in-number
  in-data segment-confirms net-l@ to in-confirms  true ;

\ The answer to what belongs to no connection, so that the other side does not wait
: send-refusal ( -- )
  flag-reset flag? if exit then
  from-address protocol-tcp from-mac start-packet
  in-data segment-to net-w@  in-data segment-from net-w@
  flag-confirm flag? if in-confirms 0 segment-header flag-reset else
    0  in-number in-size +  flag-start flag? if 1+ then  flag-end flag? if 1+ then
    $ffffffff and  segment-header  flag-reset flag-confirm or
  then 0 put-header  finish-segment ;

\ ---- The answer to the first segment. It has options: a number, a length, the content.

: option-size ( -- n ) \ the longest segment that the other side takes
  in-data segment-header + { at }
  begin at 4 + in-text <= while
    at c@ case
      0 of default-size exit endof
      1 of 1 +to at endof
      2 of at 2 + net-w@ exit endof
      at 1+ c@ 2 max +to at
    endcase
  repeat default-size ;
: handle-first ( -- )
  flag-confirm flag? 0= if exit then
  in-confirms sent-end @ <> if send-refusal exit then
  flag-reset flag? if refused break-off exit then
  flag-start flag? 0= if exit then
  in-number 1 seq+ dup receive-next !  dup taken !  window-end !
  in-confirms dup confirmed !  dup send-next !  repair-end !
  option-size max-segment min 64 max far-size !
  in-data segment-window net-w@ far-window !
  far-size @ 4 * allowed !  ring-size careful-from !
  tries @ 1 = if uptime timed-from @ - measured then  new-patience
  0 tries !  0 due !  from-mac far-mac move-mac
  connected phase !  true owe-answer ! ;

\ ---- What the other side confirms

: grow ( n -- ) \ so many bytes got through, so the network may have room for more
  far-size @ min  allowed @ careful-from @ >= if far-size @ * allowed @ / 1 max then
  allowed @ + ring-size min allowed ! ;
: repairing? ( -- flag ) repair-end @ confirmed @ seq- 0> ;
: newly-confirmed ( n -- )
  in-confirms confirmed !
  send-next @ in-confirms seq- 0< if in-confirms send-next ! then
  timing @ if in-confirms timed @ seq- 0< 0= if
    uptime timed-from @ - measured  false timing ! then then
  new-patience  0 due !  0 tries !  0 repeats !
  \ If that is still not all that was sent before a loss, there is another gap.
  repairing? if drop true gap? ! else grow  in-confirms repair-end ! then ;
\ When a segment is lost, the other side confirms the same number for each one after it. Three
\ times is enough to be sure, and is faster than to wait.
: confirmed-again ( -- )
  1 repeats +!  repeats @ 3 = repairing? 0= and if
    slow-down  careful-from @ allowed !  sent-end @ repair-end !  true gap? ! then ;
: handle-confirms ( -- flag ) \ whether it makes sense
  { | new window }
  in-confirms sent-end @ seq- 0> if true owe-answer ! false exit then
  in-confirms confirmed @ seq- to new  new 0< if true exit then
  in-data segment-window net-w@ to window
  new 0=  window far-window @ = and  in-size 0= and  unconfirmed 0> and
  flag-end flag? 0= and if confirmed-again then
  new 0>  in-number receive-next @ seq- 0< 0= or if
    window far-window !
    window 0= if 0 tries ! then          \ it is alive, so the OS goes on asking for room
  then
  new if new newly-confirmed then  true ;

\ ---- Data. What comes too early is kept, but only one such part.

: already ( n -- ) \ the first n bytes are there
  dup in-text + to in-text  in-size swap - to in-size  receive-next @ to in-number ;
: cut-to-window ( distance -- )
  window swap - 0 max dup in-size < if
    to in-size  in-flags flag-end invert and to in-flags  true owe-answer !
  else drop then ;
: store-text ( -- ) in-text in-size in-number receive-ring into-ring ;
: no-early ( -- ) 0 early-start !  0 early-end ! ;
: keep-early ( -- )
  in-size 0= if exit then
  in-number in-size seq+ { end }
  early-start @ early-end @ = if in-number early-start !  end early-end ! then
  in-number early-end @ seq- 0>  end early-start @ seq- 0< or if exit then
  store-text
  in-number early-start @ seq- 0< if in-number early-start ! then
  end early-end @ seq- 0> if end early-end ! then ;
: use-early ( -- ) \ if the gap in front of it is closed
  early-start @ early-end @ = if exit then
  early-start @ receive-next @ seq- 0> if exit then
  early-end @ receive-next @ seq- 0> if early-end @ receive-next ! then  no-early ;

: handle-text ( -- )
  in-number receive-next @ seq- { ahead }
  in-size 0=  flag-end flag? 0= and  ahead 0< 0= and if exit then
  they-ended @ if true owe-answer ! exit then
  ahead 0< if
    true owe-answer !
    ahead negate in-size > if exit then
    ahead negate already  0 to ahead
  then
  \ No program reads this any more. The other side is told so once it has all that was sent.
  closing @ in-size 0> and if
    all-confirmed? if send-reset release-connection then exit then
  ahead cut-to-window
  ahead 0> if keep-early send-answer exit then
  store-text  receive-next @ in-size seq+ receive-next !  true owe-answer !
  flag-end flag? if receive-next @ 1 seq+ receive-next !  true they-ended !  no-early
  else use-early then ;

: handle-connected ( -- )
  in-number receive-next @ seq-          \ how far it is ahead
  flag-reset flag? if
    \ Only with the exact number, so that a stranger cannot guess it easily
    dup 0= if drop cut-off break-off exit then
    0 window within if send-answer then exit then
  drop
  flag-start flag? if send-answer exit then
  flag-confirm flag? 0= if exit then
  handle-confirms if from-mac far-mac move-mac  handle-text then ;

: handle-tcp ( -- )
  open-segment 0= if exit then
  in-data segment-to net-w@  in-data net-w@  from-address find-connection
  dup 0= if drop send-refusal exit then  to tcp
  phase @ case
    asking of handle-first endof
    connected of handle-connected endof
    ended of send-refusal endof
    lingering of flag-end flag? if send-answer then endof
  endcase ;
