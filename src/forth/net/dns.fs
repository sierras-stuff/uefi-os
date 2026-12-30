\ Names of computers. A name server knows their addresses.

: .address ( address -- )
  base @ >r decimal
  0 24 do dup i rshift 255 and 0 .r  i if [char] . emit then -8 +loop drop
  r> base ! ;

\ "10.0.2.2" as an address
: small-number { text length | n -- n true | false } \ up to 255, in decimal
  length 1 4 within 0= if false exit then
  text length bounds do
    i c@ [char] 0 - dup 10 u< 0= if drop false exit then  n 10 * + to n
  loop  n 256 < if n true else false then ;
: text>address { text length | address -- address true | false }
  text length [char] . count-char 3 <> if false exit then
  text length 4 0 do                     \ what is left
    [char] . split small-number 0= if 2drop false exit then
    address 8 lshift or to address
  loop 2drop  address true ;

\ A question has the name as parts with their lengths in front. An answer repeats the
\ question, and then has a list of facts about names.

0 value dns-socket
0 value dns-number
0 value dns-server                       \ who is asked
0 value dns-ms                           \ how long that took
512 constant dns-room
create dns-message dns-room allot
0 value dns-length
0 value dns-start  0 value dns-end       \ of the answer

: bad-name ( -- ) true abort" that is not the name of a computer" ;
: put-part ( text length -- )
  dup 1 64 within 0= if bad-name then  dup put-c put-bytes ;
: put-name ( text length -- )
  dup 1 254 within 0= if bad-name then
  2dup s" ." text= if 1- then            \ the name above all others
  begin dup while [char] . split put-part repeat 2drop  0 put-c ;
\ Name servers send 512 bytes at most, unless the question says that there is room for more. That
\ takes a fact of a kind of its own.
41 constant kind-room
: make-question ( text length kind room | 0 -- )
  alone { text length kind room }
  random $ffff and to dns-number  dns-message put-at
  dns-number put-w  $0100 put-w  1 put-w  0 put-w 0 put-w  room 0<> 1 and put-w    \ one question
  text length put-name  kind put-w  1 put-w                \ on the internet
  room if 0 put-c  kind-room put-w  room put-w  6 put-zeros then
  dns-message put-length to dns-length ;

: check-place ( address -- address )
  dup dns-end u> abort" the name server sent something wrong" ;
: skip-name ( address -- address ) \ its end can be a reference to another place
  begin check-place dup c@ dup 192 < while
    dup 0= if drop 1+ exit then  + 1+
  repeat drop 2 + ;
\ Reading goes on from PLACE, and each step checks that it is still inside.
0 value place
: pass   ( n -- address ) place tuck + check-place to place ;
: next-c ( -- n ) 1 pass c@ ;
: next-w ( -- n ) 2 pass net-w@ ;
: next-l ( -- n ) 4 pass net-l@ ;
: pass-name ( -- ) place skip-name check-place to place ;
: header-w ( offset -- n ) dns-start + net-w@ ;            \ from the first 12 bytes
: pass-questions ( -- )
  dns-start 12 + to place  4 header-w 0 ?do pass-name 4 pass drop loop ;
: find-fact ( -- address | 0 ) \ the first that is an address
  { | kind class length }
  pass-questions
  6 header-w 0 ?do
    pass-name  next-w to kind  next-w to class  next-l drop  next-w to length
    length pass                          \ what it says
    kind 1 =  class 1 = and  length 4 = and if net-l@ exit then drop
  loop 0 ;

: our-answer? { text length address port -- flag } \ if so, we can read it
  text to dns-start  text length + to dns-end
  port 53 =  address dns-server = and  length 12 < 0= and  0= if false exit then
  0 header-w dns-number =  2 header-w $8000 and 0<> and ;
: await-answer { ms | end -- flag }
  uptime ms + to end
  begin end uptime - dup 0> while
    dns-socket receive-udp if our-answer? if true exit then then
  repeat drop false ;
: ask-server ( -- ) \ sends the question until there is an answer
  { | start }
  3 0 do
    uptime to start
    dns-message dns-length dns-server 53 dns-socket  dns-server mac-for  send-message
    2000 await-answer  uptime start - to dns-ms
    if exit then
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
  name-server to dns-server  1 0 make-question  ask-server
  2 header-w 15 and
  dup 3 = abort" there is no computer of that name"
  abort" the name server has a problem"
  find-fact dup 0= abort" that name has no address" ;
: look-up ( text length -- address )
  name-server 0= abort" there is no name server"
  ['] ask-address with-dns ;
