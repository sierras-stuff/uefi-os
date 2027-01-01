\ The command DATE, which prints the date and the time.

: two-digits ( n -- ) dup 10 < if ." 0" then 0 .r ;
: show-date ( -- )
  time&date { seconds minutes hours day month year }
  year 0 .r ." -" month two-digits ." -" day two-digits space
  hours two-digits ." :" minutes two-digits ." :" seconds two-digits cr ;
