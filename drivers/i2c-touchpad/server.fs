\ Looking for the touchpad, and waiting for its reports. Its interrupt goes through a chip that serves all pins of the processor and
\ would need a driver of its own. Instead, this looks at the pin from time to time, which takes less than a microsecond.

\ ---- What the command TOUCHPAD shows. Much can differ from one laptop to the next, so it tells everything that was tried.

2000 constant most-notes
most-notes buffer: notes  0 value notes-length
: note ( text length -- )
  most-notes notes-length - min { text length }  text notes notes-length + length move  length +to notes-length ;
create one-char 0 c, align
: note-char ( char -- ) one-char c!  one-char 1 note ;
: note-line ( text length -- ) note  10 note-char ;
: note-number ( n -- ) n>text note ;
: note-hex ( n -- ) base @ swap hex n>text s" $" note note base ! ;
: note-name { name -- } name if 4 0 do name i 8 * rshift 255 and note-char loop else s" ?" note then ;

\ ---- Finding it

create usual-addresses $2c , $15 ,       \ of touchpads by Synaptics and Elan
0 value failures
: try-address { address -- found? }
  address 0= if false exit then
  address to pad
  s"   address " note address note-hex
  find-description 0= if
    last-failure if s" : no answer" else s" : no description" then note-line false exit
  then
  s" : maker " note maker note-hex s" , model " note model note-hex
  start-pad dup if s" , a touchpad" else s" , no touchpad" then note-line ;
: try-controller { place candidate -- found? }
  place to controller
  s" controller " note place note-hex
  start-i2c 0= if s"  does not answer" note-line false exit then  s" " note-line
  candidate pad-pin @ to pin
  candidate pad-address @ try-address if true exit then
  2 0 do
    usual-addresses i 8 * + @ dup candidate pad-address @ <> if
      candidate pad-pin @ to pin  try-address if true unloop exit then
    else drop then
  loop false ;
: note-candidate { candidate -- }
  s" The firmware describes an input device on bus " note candidate pad-bus @ note-name
  s" , address " note candidate pad-address @ note-hex  s" , pin " note candidate pad-pin @ note-number  s" ." note-line ;
: try-candidate { candidate | place -- found? }
  candidate note-candidate
  candidate pad-bus @ dup if bus-named then to place
  place if place candidate try-controller exit then
  \ Only if the bus is unknown, as other devices could misunderstand what this sends.
  most-controllers 0 do  i 4096 * first-controller +  candidate try-controller if true unloop exit then  loop false ;
: note-result ( found? -- )
  if
    s" It works. A report has room for " note slot-count note-number s"  fingers, and " note
    pin 0< if s" the driver keeps asking for reports." else s" pin " note pin note-number s"  says when there is one." then note-line
  else s" No touchpad was found." note-line then ;
: find-pad { | found? -- found? }
  0 to notes-length  search-firmware
  pad-count 0= if s" The programs of the firmware name no input device on an I2C bus." note-line then
  pad-count 0 ?do i nth-pad try-candidate if true to found? leave then loop
  found? dup note-result ;

\ ---- At work

8 constant busy-interval  30 constant idle-interval      \ milliseconds
1000 constant busy-time                  \ after the last report
0 value last-report
: next-look ( -- time )
  uptime  dup last-report - busy-time < tapping? or if busy-interval else idle-interval then + ;
20 constant most-failures
: tend-pad ( -- )
  0 to last-failure  use-reports if uptime to last-report then  uptime end-tap
  \ Without a pin, a device that has nothing to report can also refuse to answer.
  last-failure 0<> pin 0< 0= and if 1 +to failures else 0 to failures then
  failures most-failures > if \ It may have lost its settings, for example after a power failure of its own.
    0 to failures  forget-fingers  start-i2c if start-pad drop then
  then ;
: touchpad-reply ( text length code -- text length code ) drop 2drop notes notes-length 0 ;
: run-i2c-touchpad { | found? -- }
  ['] find-pad catch ?dup if drop s" The search has ended with an error." note-line false then to found?
  begin
    here 0  found? if next-look else uptime 60000 + then  wait-changes if ['] touchpad-reply serve-message then
    found? if ['] tend-pad catch drop then
  again ;

export run-i2c-touchpad
