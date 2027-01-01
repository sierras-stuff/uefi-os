\ The command that opens a page. An error in the address comes before the window.
: web ( "address" -- )
  parse-name dup if 2dup set-target  s" Web" open-with else 2drop s" Web" start-application then ;
' offer-addresses 1 completes web

export web
