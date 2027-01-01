\ Registers of devices, which have 32 bits each

: bits-on  ( bits address -- ) dup l@ rot or swap l! ;
: bits-off ( bits address -- ) dup l@ rot invert and swap l! ;
: address! ( n address -- ) over 32 rshift over 4 + l!  l! ;     \ takes two of them
$ffffffff constant all-bits              \ In many, writing ones clears what happened before.
: beyond-32-bits? ( address -- flag ) all-bits u> ;              \ Some devices can only reach the first 4 GiB.
: wait-until-clear { bits address | start -- flag }
  uptime to start
  begin address l@ bits and while  start too-late? if false exit then  repeat true ;

export bits-on bits-off address! all-bits beyond-32-bits?
