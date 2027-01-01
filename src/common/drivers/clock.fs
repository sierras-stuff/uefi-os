\ The date and the time, for everybody. The driver of the clock answers each message with one number, which has six bits for each part
\ except the year at the top.

: time&date ( -- seconds minutes hours day month year )
  clock-driver 0= abort" this computer has no clock"
  0 0 0 clock-driver ask-server nip nip
  5 0 do dup 63 and swap 6 rshift loop  2000 + ;

export time&date
