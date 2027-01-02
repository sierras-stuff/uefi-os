\ The command TOUCHPAD shows what the driver has found while looking for the touchpad.

default-words system-words internals driver-words internals
part touchpad-command

: pad-driver ( -- server | 0 )
  server-count 0 ?do i nth-server s" i2c-touchpad" of-driver? if i nth-server unloop exit then loop 0 ;
: show-touchpad ( -- )
  cr pad-driver ?dup 0= if ." There is no touchpad that has a driver." cr exit then
  >r here 0 0 r> ask-server drop type ;

export show-touchpad
