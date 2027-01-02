\ From fingers to movements of the pointer, turns of the wheel and clicks.
\
\   one finger                     moves the pointer
\   two fingers                    turn the wheel
\   a short touch                  clicks: with one finger left, with two right, and with three in the middle
\   pressing the pad               clicks, and holds the button as long: with two fingers, or at the lower right, the right one
\
\ While the pad is pressed, another finger can move the pointer.

structure
  cell: finger-used
  cell: finger-number
  cell: finger-x  cell: finger-y
  cell: finger-right  cell: finger-down  \ how far it has moved since the last time
  cell: finger-seen                      \ in the current reports
end-structure finger-size
5 finger-size table: nth-finger
: each-finger ( xt -- ) ['] nth-finger room-of 0 do i nth-finger finger-used @ if i nth-finger over execute then loop drop ;

: finger-of { number | free -- finger } \ the one with this number, or a new one
  0 to free
  ['] nth-finger room-of 0 do
    i nth-finger finger-used @ if
      i nth-finger finger-number @ number = if i nth-finger unloop exit then
    else free 0= if i nth-finger to free then then
  loop
  free 0= if ['] nth-finger another-entry to free then
  free finger-size erase  number free finger-number !  free ;
: note-finger { x y number | finger -- }
  number finger-of to finger
  finger finger-used @ if x finger finger-x @ - finger finger-right !  y finger finger-y @ - finger finger-down ! then
  x finger finger-x !  y finger finger-y !  true finger finger-used !  true finger finger-seen ! ;
: drop-unseen ( finger -- ) dup finger-seen @ over finger-used !  false swap finger-seen ! ;
variable fingers-now
: count-finger ( finger -- ) drop 1 fingers-now +! ;
: fingers ( -- n ) 0 fingers-now !  ['] count-finger each-finger  fingers-now @ ;
: clear-way ( finger -- ) 0 over finger-right !  0 swap finger-down ! ;
: forget-finger ( finger -- ) false swap finger-used ! ;

\ ---- Moving the pointer. Distances depend on the pad, so they are made from its width.

900 constant pad-pixels                  \ A slow finger moves the pointer this far across the whole pad,
4 constant most-faster                   \ and a fast one up to this many times as far.
0 value rest-right  0 value rest-down    \ less than a pixel, in 256ths
0 value last-time
0 value fastest                          \ the finger that has moved most
: finger-way ( finger -- n ) dup finger-right @ abs swap finger-down @ abs + ;
: compare-finger ( finger -- ) fastest if dup finger-way fastest finger-way > if to fastest else drop then else to fastest then ;
: fastest-finger ( -- finger | 0 ) 0 to fastest  ['] compare-finger each-finger  fastest ;
: >pixels ( n -- pixels ) pad-pixels 256 * * pad-wide / ;        \ in 256ths
\ The factor in 256ths, from the speed in 256ths of a pixel for each millisecond
: faster { way time -- factor } way time / 64 - 2* 256 + 256 max  most-faster 256 * min ;
: whole-pixels ( n rest -- pixels rest ) + 256 /mod swap ;
: pointer-way { time | finger right down factor -- right down }
  fastest-finger to finger  finger 0= if 0 0 exit then
  finger finger-right @ >pixels to right  finger finger-down @ >pixels to down
  right abs down abs + time faster to factor
  right factor * 256 / rest-right whole-pixels to rest-right
  down factor * 256 / rest-down whole-pixels to rest-down ;

\ ---- Turning the wheel

25 constant pad-turns                    \ for the whole width
0 value turn-way  0 value rest-turn
: add-turn ( finger -- ) finger-down @ +to turn-way ;
: wheel-way ( -- turned ) \ The mean of both fingers counts.
  0 to turn-way  ['] add-turn each-finger
  turn-way pad-turns * rest-turn +  pad-wide 2* /mod swap to rest-turn ;

\ ---- Buttons, as in MOVE-MOUSE: 1 is the left one, 2 the right one, and 4 the one in the middle.

200 constant tap-time  60 constant click-time    \ milliseconds
0 value touch-start  0 value touch-way  0 value touch-most  false value touch-pressed
0 value tap-button  0 value tap-end
0 value pressed-button                   \ by pressing the pad
0 value last-buttons
: at-lower-right? ( finger -- flag )
  dup finger-x @ pad-left - pad-wide 58 * 100 / >  swap finger-y @ pad-top - pad-high 80 * 100 / > and ;
: button-for ( -- n ) \ when the pad gets pressed
  fingers case
    0 of 1 endof
    1 of fastest-finger at-lower-right? if 2 else 1 then endof
    2 swap
  endcase ;
: use-pad-button ( pressed? -- )
  if pressed-button 0= if button-for to pressed-button then  true to touch-pressed else 0 to pressed-button then ;
: tap-button-for ( n -- button ) case 1 of 1 endof 2 of 2 endof 3 of 4 endof 0 swap endcase ;
: end-touch { time -- }
  time touch-start - tap-time <  touch-way pad-wide 40 / < and  touch-pressed 0= and if
    touch-most tap-button-for to tap-button  time click-time + to tap-end
  then
  0 to touch-most ;
: follow-touch { time now -- } \ NOW is how many fingers there are.
  now 0= if touch-most if time end-touch then exit then
  touch-most 0= if time to touch-start  0 to touch-way  pressed-button 0<> to touch-pressed then
  now touch-most max to touch-most  fastest-finger finger-way +to touch-way ;

: send-mouse { right down buttons turned -- } \ only if something has changed
  right down or turned or 0=  buttons last-buttons = and if exit then
  buttons to last-buttons  right down buttons turned move-mouse ;
: all-buttons ( others -- buttons ) pressed-button or tap-button or ;
0 value other-buttons

\ ---- The reports

\ The fingers can be spread over several reports. The first one says how many there are, and the others say 0.
0 value fingers-missing
500 constant stale-time                  \ After such a pause, the numbers of fingers may mean others.
: begin-fingers { time -- } time last-time - stale-time > if ['] forget-finger each-finger then ;
: end-fingers { time pressed? | now passed right down turned -- }
  ['] drop-unseen each-finger  pressed? use-pad-button  fingers to now  0 to right  0 to down  0 to turned
  time last-time - 1 max 50 min to passed  time to last-time
  time now follow-touch
  now 2 = pressed-button 0= and if wheel-way to turned else now if passed pointer-way to down to right then then
  right down other-buttons all-buttons turned send-mouse
  ['] clear-way each-finger ;
: use-slot { slot report length -- }
  slot slot-touches @ report length field-value 0= if exit then
  slot slot-sure @ ?dup if report length field-value 0= if exit then then
  slot slot-x @ report length field-value  slot slot-y @ report length field-value
  slot slot-number @ ?dup if report length field-value else 0 then  note-finger ;
: field-in? ( field number -- flag ) swap dup if field-report @ = else nip then ;
: flag-in { field report length -- flag } field if field report length field-value 0<> else false then ;
: use-fingers { number report length time | told -- }
  count-field number field-in? if count-field report length field-value else 0 then to told
  told if told to fingers-missing then
  fingers-missing 0= told or if time begin-fingers then
  slot-count 0 ?do
    i nth-slot slot-x @ number field-in? if
      \ Without a number of fingers, all parts of the report count.
      count-field 0= fingers-missing 0> or if i nth-slot report length use-slot then  -1 +to fingers-missing
    then
  loop
  fingers-missing 0 max to fingers-missing
  left-button report length flag-in 1 and  right-button report length flag-in 2 and or to other-buttons
  fingers-missing 0= if
    time  pad-button report length flag-in  end-fingers
  then ;
\ Some touchpads go on as a mouse.
: mouse-field ( page usage -- field | 0 ) >r >r input-field r> r> mouse-device find-field ;
: mouse-value { page usage report length -- n }
  page usage mouse-field ?dup if report length field-value else 0 then ;
: use-mouse { report length -- }
  desktop-page $30 report length mouse-value  desktop-page $31 report length mouse-value
  button-page 1 report length mouse-value 1 and  button-page 2 report length mouse-value 1 and 2* or
  button-page 3 report length mouse-value 1 and 4 * or
  desktop-page $38 report length mouse-value negate  send-mouse ;
: use-report { number report length time -- } \ REPORT is what follows after the number.
  0 nth-slot slot-x @ number field-in? if number report length time use-fingers exit then
  desktop-page $30 mouse-field number field-in? if report length use-mouse then ;

\ A click ends on its own, so the driver calls this from time to time while TAPPING?.
: tapping? ( -- flag ) tap-button 0<> ;
: end-tap ( time -- )
  tap-button 0= if drop exit then
  tap-end < if exit then  0 to tap-button  0 0 other-buttons all-buttons 0 send-mouse ;
: forget-fingers ( -- ) \ before the touchpad starts again
  ['] forget-finger each-finger  0 to fingers-missing  0 to pressed-button  0 to tap-button  0 to other-buttons
  0 to touch-most  0 0 0 0 send-mouse ;

export use-report tapping? end-tap forget-fingers fingers
