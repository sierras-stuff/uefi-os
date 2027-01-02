\ DIG shows all that a name server says about a name, while HOST only shows an address.
\
\ An answer has three lists of facts (called records): the answer itself, who is responsible for the
\ name, and what else could be of use. Each fact has a name, a kind, and data in the format
\ of that kind.

\ ---- Kinds of facts

16 constant kind-size                    \ the number, and the name with its length
: kind ( n "name" -- ) , here 8 allot >r parse-name r> place-text ;
create kinds
  1 kind A      2 kind NS    5 kind CNAME   6 kind SOA   12 kind PTR   15 kind MX
 16 kind TXT   28 kind AAAA  33 kind SRV   257 kind CAA  255 kind ANY
here constant kinds-end

: same-letters? { text length text2 length2 -- flag } \ capital or not
  length length2 <> if false exit then
  length 0 ?do text i + c@ capital  text2 i + c@ capital <> if false exit then loop true ;
: find-kind { text length -- n true | false }
  kinds-end kinds do
    text length i cell+ count same-letters? if i @ true exit then
  kind-size +loop false ;
: .kind ( n -- )
  kinds-end kinds do dup i @ = if drop i cell+ count type unloop exit then kind-size +loop
  ." type " 0 .r ;

\ ---- Reading the answer

0 value fact-end
: bad-answer ( -- ) true abort" the name server sent something wrong" ;

\ Control characters would change the screen, so their codes are shown.
: .safe ( text length -- )
  bounds ?do
    i c@ dup printable? if emit else
      ." \" dup 100 / 0 .r  dup 10 / 10 mod 0 .r  10 mod 0 .r then
  loop ;

\ A part of a name can be a reference to an earlier name. Each has to lead further back, or reading
\ a name might never end.
: .parts { at | start size -- }
  at to start
  begin at check-place c@ to size  size while
    size 64 < if
      at 1+ size  2dup + check-place drop  .safe  [char] . emit  size 1+ +to at
    else
      size 192 < if bad-answer then
      at net-w@ $3fff and dns-start + to at
      at start u< 0= if bad-answer then  at to start
    then
  repeat ;
: .name ( -- )
  place check-place c@ 0= if [char] . emit then            \ the name above all others
  place .parts  pass-name ;

\ An IPv6 address has eight numbers. "::" stands for the longest row of zeros.
0 value zeros-at  0 value zeros
: zeros-from { address n | count -- count } \ how many of the numbers are 0 from the nth on
  begin n 8 < while
    address n 2* + w@ if count exit then  1 +to n  1 +to count
  repeat count ;
: find-zeros ( address -- )
  1 to zeros  -1 to zeros-at             \ a single one is written out
  8 0 do dup i zeros-from dup zeros > if to zeros i to zeros-at else drop then loop drop ;
: .address6 { address | n -- }
  address find-zeros  base @ hex
  begin n 8 < while
    n zeros-at = if ." ::"  zeros +to n else
      address n 2* + net-w@ 0 .r  1 +to n
      n 8 <  n zeros-at <> and if [char] : emit then
    then
  repeat base ! ;

: .quoted ( n -- ) [char] " emit dup pass swap .safe [char] " emit ;
: .rest ( -- ) \ of a fact of an unknown kind
  base @ >r hex
  begin place fact-end u< while next-c dup 16 < if [char] 0 emit then 0 .r repeat
  r> base ! ;
: .data ( kind -- )
  case
    1  of next-l .address endof
    28 of 16 pass .address6 endof
    2  of .name endof   5 of .name endof   12 of .name endof
    15 of next-w . .name endof
    16 of begin next-c .quoted place fact-end u< while space repeat endof
    33 of next-w . next-w . next-w . .name endof
    6  of .name space .name  5 0 do space next-l 0 .r loop endof
    257 of next-c . next-c .quoted space  fact-end place - 0 max .quoted endof
    .rest
  endcase ;

: .fact ( -- )
  cr 2 spaces .name 2 spaces
  next-w next-w drop                     \ the class is always the internet
  next-l 0 .r ."  s  "  dup .kind 2 spaces
  next-w place + check-place to fact-end
  .data  fact-end to place ;
: skip-fact ( -- ) pass-name 8 pass drop  next-w pass drop ;
: room-fact? ( -- flag ) place skip-name check-place net-w@ kind-room = ;
: .facts { n text length | shown? -- } \ with the text above, if there are any
  n 0 ?do
    room-fact? if skip-fact else
      shown? 0= if cr text length type  true to shown? then  .fact
    then
  loop ;

\ ---- Long answers. If a message has no room for all of it, the server says so, and sends the rest only over
\ a connection. There, each question and answer has its length in front.

65537 constant long-room
0 value long-answer                      \ memory for the longest one
0 value long-length                      \ how much of it has come
5000 constant long-patience              \ ms without anything new
: check-time ( start -- ) uptime swap - long-patience > abort" the name server does not answer" ;
: connect-for-long ( -- connection )
  uptime { start | connection }
  begin dns-server 53 try-open 0= while start check-time 1 ms repeat to connection
  begin connection connected? 0= while start check-time 1 ms repeat  connection ;
: ask-over { connection | number -- } \ the question that MAKE-QUESTION has left
  random $ffff and to number
  number dns-message net-w!  dns-length long-answer net-w!
  long-answer 2 connection send-tcp  dns-message dns-length connection send-tcp
  0 to long-length ;
: long-complete? ( -- flag )
  long-length 2 < if false else long-answer net-w@ 2 + long-length <= then ;
: receive-long { connection | text length -- }
  begin long-complete? 0= while
    long-patience connection receive-tcp 0= abort" the name server does not answer"
    long-room long-length - min to length to text
    length 0= abort" the connection has ended too early"
    text long-answer long-length + length move  length +to long-length
  repeat ;
: check-long ( -- ) \ It must be an answer to this question.
  long-answer net-w@ 12 <  long-answer 2 + net-w@ dns-message net-w@ <> or
  long-answer 4 + net-w@ $8000 and 0= or if bad-answer then ;
: fetch-long ( -- ) \ The connection ends with this process, also after an error.
  long-room 4095 + 4096 / pages dup 0= abort" there is not enough memory" to long-answer
  connect-for-long dup ask-over receive-long check-long
  long-answer 2 + to dns-start  dns-start long-answer net-w@ + to dns-end ;
: cut-short? ( -- flag ) 2 header-w $200 and 0<> ;

\ ---- The command

\ What a name server says, as it came, and how many ms that took. The kind is a number in KINDS.
: query-names ( name length kind server -- text length ms )
  uptime { name length kind server start }
  begin server kind 2 name length net-query ask-network later? while start wait-more repeat ;

0 value wanted-kind  0 value wanted-server
0 value dns-ms                           \ how long the answer took
create back-name 32 allot
\ The name that belongs to an address is found with a name made of the address, which has the
\ numbers in reverse order.
: name-of-address ( address -- text length )
  0 back-name c!
  4 0 do
    dup 255 and n>text back-name append-text  [char] . back-name append-char  8 rshift
  loop drop
  s" in-addr.arpa" back-name append-text  back-name count ;

: .outcome ( -- )
  2 header-w 15 and case
    0 of 6 header-w 0= if cr ." nothing of this kind is known about that name" then endof
    3 of cr ." there is no such name" endof
    5 of cr ." the name server refuses to answer" endof
    cr ." the name server reports problem " dup 0 .r
  endcase ;
-28 constant stopped-code                \ of Ctrl-C, see errors.c
: complete-answer ( -- error? ) \ An error is no reason to hide the first part.
  uptime { start }
  cut-short? 0= if false exit then
  ['] fetch-long catch  dup stopped-code = if throw then  0<>
  uptime start - +to dns-ms ;
: .answer ( -- )
  complete-answer { failed? }
  .outcome
  pass-questions
  6 header-w s" answer:" .facts
  8 header-w s" responsible for this name:" .facts
  10 header-w s" also:" .facts
  cut-short? if
    cr ." The answer does not fit in one message, so a part of the answer is missing."
    failed? if cr ." The error above has prevented fetching all of the answer over a connection." then
  then
  cr ." from " dns-server .address ."  in " dns-ms 0 .r ."  ms" cr ;

\ The words that read a message use these variables. In this process, they belong to this command alone.
: keep-answer { text length ms server -- }
  server to dns-server  ms to dns-ms  length max-message min to length
  text dns-answer length move  dns-answer to dns-start  dns-answer length + to dns-end ;
: dig { name length kind server -- }
  name length kind server query-names  server keep-answer
  name length kind max-message make-question  .answer ;

\ What was typed: a name, and before or after it a kind and the "@" with the name of a server
: take-option { text length -- }
  length if text c@ [char] @ = else false then if
    text length 1 /string find-address to wanted-server exit then
  text length find-kind 0= if text length s" is not a kind of record" error-about then  to wanted-kind ;
0 value name-typed  0 value name-length
: take-part { text length -- } \ one of them
  name-length 0= text c@ [char] @ <> and if
    text to name-typed  length to name-length
    text length text>address if drop 12 else 1 then to wanted-kind
  else text length take-option then ;
: show-records { text length rest more | name size -- } \ the first one, and the rest of the line
  network-status drop nip nip nip to wanted-server         \ the usual one
  length if text length take-part then
  begin rest more next-name dup while take-part  to more to rest repeat  2drop 2drop
  name-typed to name  name-length to size
  size 0= abort" say which computer: its name or address"
  wanted-server 0= abort" there is no name server"
  name size text>address if name-of-address to size to name then
  name size wanted-kind wanted-server dig ;

export show-records
