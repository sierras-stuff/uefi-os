\ The clock that runs while the computer is off. The BIOS of early PCs decided how it is read: through
\ two ports, one register at a time.

: clock-register ( n -- n ) $70 port-c!  $71 port-c@ ;
\ The numbers consist of decimal digits of four bits, unless a bit in register 11 says otherwise.
: clock-number ( register -- n )
  clock-register  11 clock-register 4 and 0= if dup 4 rshift 10 * swap 15 and + then ;

create clock-parts 9 c, 8 c, 7 c, 4 c, 2 c, 0 c,         \ year, month, day, hours, minutes, seconds
: read-clock ( -- n ) \ all in one number, with six bits for each part except the year at the top
  begin 10 clock-register $80 and 0= until               \ while it does not change
  0  6 0 do 64 *  clock-parts i + c@ clock-number  or loop ;
\ It can still change between two of the parts, so this reads it until nothing has.
: steady-clock ( -- n ) read-clock begin read-clock 2dup <> while nip repeat drop ;

\ The answer is the number, whatever the message says.
: clock-reply ( text length code -- text length time ) drop steady-clock ;
: run-clock ['] clock-reply serve-messages ;
server: clock-driver run-clock
  $70 2 uses-ports
clock-driver start-server

\ For everybody
: time&date ( -- seconds minutes hours day month year )
  0 0 0 clock-driver ask-server nip nip
  5 0 do dup 63 and swap 6 rshift loop  2000 + ;

export clock-driver time&date
