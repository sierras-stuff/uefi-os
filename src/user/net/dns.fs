\ DNS: names of computers. A name server knows their addresses.
\
\ A question has the name as parts with their lengths in front. An answer repeats the
\ question, and then has a list of facts about names.

0 value dns-number
0 value dns-server                       \ who is asked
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
  { text length kind room }
  dns-message put-at
  0 put-w  $0100 put-w  1 put-w  0 put-w 0 put-w  room 0<> 1 and put-w    \ its number comes later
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

\ ---- Questions that are not answered yet. A request that comes again is recognized by its content.

structure
  cell: query-socket                     \ or 0, if this place is free
  cell: query-number                     \ is also in the answer
  cell: query-server
  cell: query-tries
  cell: query-sent                       \ when that was
  cell: query-used                       \ when somebody asked for it
  cell: query-length
  dns-room bytes: query-text
end-structure query-size
4 constant max-queries                   \ Others need sockets, too.
max-queries query-size table: nth-query
3 constant max-query-tries  2000 constant query-patience

: end-query ( query -- ) dup query-socket @ close-socket  0 swap query-socket ! ;
: same-query? { query -- flag } \ as the one that was just made
  query query-socket @ 0= if false exit then
  query query-server @ dns-server =
  query query-text query query-length @  dns-message dns-length text= and ;
: end-old-queries ( -- ) \ for which nobody asks any more
  max-queries 0 do
    i nth-query dup query-socket @ 0<>  over query-used @ uptime query-patience - < and
    if end-query else drop then
  loop ;
: new-query { | query -- query }
  end-old-queries
  max-queries 0 do
    i nth-query to query
    query query-socket @ 0= if
      0 for-server open-socket query query-socket !  random $ffff and query query-number !
      dns-server query query-server !  0 query query-tries !
      dns-length query query-length !  dns-message query query-text dns-length move
      query exit
    then
  loop later ;
: this-query ( -- query )
  max-queries 0 do i nth-query dup same-query? if unloop exit then drop loop  new-query ;

: send-query { query | mac -- } \ again, if there was no answer for some time
  query query-tries @ 0<>  uptime query query-sent @ - query-patience < and if exit then
  query query-tries @ max-query-tries = if
    query end-query  true abort" the name server does not answer" then
  query query-server @ mac-for to mac
  query query-number @ query query-text net-w!
  query query-text query query-length @  query query-server @ 53  query query-socket @ mac send-message
  0 query query-text net-w!              \ so that it can still be compared
  uptime query query-sent !  1 query query-tries +! ;
: right-reply? { text length address port query -- flag } \ if so, it can be read
  text to dns-start  text length + to dns-end
  port 53 =  address query query-server @ = and  length 12 < 0= and  0= if false exit then
  0 header-w query query-number @ =  2 header-w $8000 and 0<> and ;
create dns-answer max-message allot
: keep-reply ( -- ) \ as its socket is closed
  dns-end dns-start - { length }
  dns-start dns-answer length move  dns-answer to dns-start  dns-answer length + to dns-end ;
: ask-name-server ( -- ms ) \ the question that was just made; then the answer can be read
  this-query { query }
  uptime query query-used !
  begin query query-socket @ take while
    query right-reply? if keep-reply  uptime query query-sent @ -  query end-query exit then
  repeat
  query send-query later ;

: check-name-server ( -- ) dns-server 0= abort" there is no name server" ;
: look-up ( text length -- address )
  name-server to dns-server check-name-server
  1 0 make-question  ask-name-server drop
  2 header-w 15 and
  dup 3 = abort" there is no computer of that name"
  abort" the name server has a problem"
  find-fact dup 0= abort" that name has no address" ;
