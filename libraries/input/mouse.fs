\ Mouse. It sends three bytes whenever it moves or a button changes: flags and buttons, horizontal
\ movement, and vertical movement. Mice with a wheel add a fourth byte for it.

4 buffer: packet                         \ the bytes so far
variable packet-received  0 packet-received !
3 value packet-size
: packet-flag? ( mask -- flag ) packet c@ and 0<> ;
: movement ( n sign -- n ) \ the sign is one of the flags
  swap packet + c@  swap packet-flag? if 256 - then ;
: turned ( -- n ) packet-size 4 = if packet 3 + c@ dup 127 > if 256 - then else 0 then ;
: use-packet ( -- )
  $c0 packet-flag? if 0 0 else           \ It moved further than fits.
    1 $10 movement  2 $20 movement negate    \ The mouse counts upwards.
  then  packet c@ 7 and  turned  move-mouse ;
: receive-mouse ( byte -- )
  \ Skip bytes until one can be the first, in case some were lost. That one has bit 3 set.
  packet-received @ 0= if dup 8 and 0= if drop exit then then
  packet packet-received @ + c!  1 packet-received +!
  packet-received @ packet-size = if 0 packet-received !  use-packet then ;
