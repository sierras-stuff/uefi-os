\ Names of computers. A name server knows their addresses.

: .address ( address -- )
  base @ >r decimal
  0 24 do dup i rshift 255 and 0 .r  i if [char] . emit then -8 +loop drop
  r> base ! ;

\ "10.0.2.2" as an address
: small-number ( text length -- n true | false ) \ up to 255, in decimal
  dup 1 4 within 0= if 2drop false exit then
  0 -rot bounds ?do
    i c@ [char] 0 - dup 10 u< 0= if 2drop false unloop exit then  swap 10 * +
  loop dup 256 < if true else drop false then ;
: text>address ( text length -- address true | false )
  0 4 0 do                               \ text length address
    -rot 2dup [char] . scan              \ address text length rest length
    2 pick over - 4 pick swap small-number 0= if 2drop 2drop drop false unloop exit then
    \ A dot has to follow, except at the end.
    over 0= i 3 = <> if 2drop 2drop 2drop false unloop exit then
    >r 2swap 2drop dup if 1 /string then
    rot 8 lshift r> or
  loop nip nip true ;

\ A question has the name as parts with their lengths in front. An answer repeats the
\ question, and then has a list of facts about names.

0 value dns-socket
0 value dns-number
0 value dns-server                       \ who is asked
0 value dns-ms                           \ how long that took
512 constant dns-room
create dns-message dns-room allot
0 value dns-place
0 value dns-start  0 value dns-end       \ of the answer

: bad-name ( -- ) true abort" that is not the name of a computer" ;
: put-part ( text length -- )
  dup 1 64 within 0= if bad-name then  dup dns-place c!
  tuck dns-place 1+ swap move  1+ +to dns-place ;
: put-name ( text length -- )
  dup 1 254 within 0= if bad-name then
  2dup s" ." text= if 1- then            \ the name above all others
  begin dup while
    2dup [char] . scan                   \ text length rest length
    2over 2 pick - put-part
    2swap 2drop dup if 1 /string then
  repeat 2drop  0 dns-place c!  1 +to dns-place ;
: make-question ( text length kind -- )
  -rot
  dns-message 12 erase  random $ffff and to dns-number
  dns-number dns-message net-w!  $0100 dns-message 2 + net-w!  1 dns-message 4 + net-w!
  dns-message 12 + to dns-place  put-name
  dns-place net-w!  1 dns-place 2 + net-w!  4 +to dns-place ;        \ on the internet

: check-place ( address -- address )
  dup dns-end u> abort" the name server sent something wrong" ;
: skip-name ( address -- address ) \ its end can be a reference to another place
  begin check-place dup c@ dup 192 < while
    dup 0= if drop 1+ exit then  + 1+
  repeat drop 2 + ;
: find-fact ( -- address | 0 ) \ the first that is an address
  dns-start 12 +
  dns-start 4 + net-w@ 0 ?do skip-name 4 + loop
  dns-start 6 + net-w@ 0 ?do
    skip-name dup 10 + check-place drop
    dup net-l@ $00010001 =  over 8 + net-w@ 4 = and if
      10 + dup 4 + check-place drop net-l@ unloop exit then
    dup 8 + net-w@ + 10 +
  loop drop 0 ;

: our-answer? ( length address port -- flag )
  53 =  swap dns-server = and  swap 12 < 0= and
  dns-start net-w@ dns-number = and  dns-start 2 + net-w@ $8000 and 0<> and ;
: await-answer ( ms -- flag )
  uptime + begin dup uptime - dup 0> while               \ end ms
    dns-socket receive-udp if
      3 pick to dns-start  2 pick dns-start + to dns-end
      our-answer? nip if drop true exit then
    then
  repeat 2drop false ;
: ask-server ( -- ) \ sends the question until there is an answer
  3 0 do
    uptime
    dns-message dns-place over - dns-server 53 dns-socket  dns-server mac-for  send-message
    2000 await-answer  uptime rot - to dns-ms
    if unloop exit then
  loop true abort" the name server does not answer" ;

\ Runs a word that asks and reads the answer. Tasks do that one after the other, because the
\ variables above are only for one question. A task that has ended does not count.
0 value dns-user
: claim-dns ( -- flag )
  alone dns-user dup this-task = swap task-exists? 0= or
  dup if this-task to dns-user then ;
: with-socket ( xt -- ) 0 open-udp to dns-socket  catch  dns-socket close-udp  throw ;
: with-dns ( xt -- )
  ['] claim-dns 30000 wait-until 0= abort" another task waits for a name server"
  ['] with-socket catch  0 to dns-user  throw ;

: ask-address ( text length -- address )
  name-server to dns-server  1 make-question  ask-server
  dns-start 3 + c@ 15 and
  dup 3 = abort" there is no computer of that name"
  abort" the name server has a problem"
  find-fact dup 0= abort" that name has no address" ;
: look-up ( text length -- address )
  name-server 0= abort" there is no name server"
  ['] ask-address with-dns ;
