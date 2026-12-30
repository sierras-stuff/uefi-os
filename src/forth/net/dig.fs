\ DIG shows all that a name server says about a name, while HOST only wants an address.
\
\ An answer has three lists of facts (called records): the answer itself, who is responsible for the
\ name, and what else could be of use. Each fact has a name, a kind, and data in the format
\ of that kind. All of it comes from outside, so every step checks that it is still inside.

\ ---- Kinds of facts

16 constant kind-size                    \ the number, and the name with its length
: kind ( n "name" -- ) , here 8 allot >r parse-name r> place-text ;
create kinds
  1 kind A      2 kind NS    5 kind CNAME   6 kind SOA   12 kind PTR   15 kind MX
 16 kind TXT   28 kind AAAA  33 kind SRV   257 kind CAA  255 kind ANY
here constant kinds-end
41 constant kind-room                    \ says how long messages can be, and is no fact

: same-letters? ( text length text length -- flag ) \ capital or not
  2 pick over <> if 2drop 2drop false exit then
  0 ?do 2 pick i + c@ capital over i + c@ capital <> if 2drop drop false unloop exit then loop
  2drop drop true ;
: find-kind ( text length -- n true | false )
  kinds-end kinds do
    2dup i cell+ count same-letters? if 2drop i @ true unloop exit then
  kind-size +loop 2drop false ;
: .kind ( n -- )
  kinds-end kinds do dup i @ = if drop i cell+ count type unloop exit then kind-size +loop
  ." type " 0 .r ;

\ ---- Reading the answer

0 value place                            \ what to read next
0 value fact-end
: bad-answer ( -- ) true abort" the name server sent something wrong" ;
: pass ( n -- address ) place tuck + check-place to place ;
: next-c ( -- n ) 1 pass c@ ;
: next-w ( -- n ) 2 pass net-w@ ;
: next-l ( -- n ) 4 pass net-l@ ;

\ Control characters would do something to the screen, so their codes are shown.
: .safe ( text length -- )
  bounds ?do
    i c@ dup printable? if emit else
      ." \" dup 100 / 0 .r  dup 10 / 10 mod 0 .r  10 mod 0 .r then
  loop ;

\ A part of a name can be a reference to an earlier name. Each has to lead further back, or a
\ name could go in circles.
: .parts ( address -- )
  dup begin                              \ start place
    check-place dup c@ ?dup while
    dup 64 < if
      swap 1+ swap 2dup + check-place drop  2dup .safe +  [char] . emit
    else
      192 < if bad-answer then
      net-w@ $3fff and dns-start +       \ start target
      2dup u> 0= if bad-answer then  nip dup
    then
  repeat 2drop ;
: .name ( -- )
  place check-place c@ 0= if [char] . emit then            \ the name above all others
  place .parts  place skip-name check-place to place ;

\ An IPv6 address has eight numbers. "::" stands for the longest row of zeros.
0 value zeros-at  0 value zeros
: zeros-from ( address n -- count ) \ how many of the numbers are 0 from the nth on
  0 begin over 8 < while                 \ address n count
    2 pick 2 pick 2* + w@ if nip nip exit then  1+ swap 1+ swap
  repeat nip nip ;
: find-zeros ( address -- )
  1 to zeros  -1 to zeros-at             \ a single one is not worth it
  8 0 do dup i zeros-from dup zeros > if to zeros i to zeros-at else drop then loop drop ;
: .address6 ( address -- )
  dup find-zeros  base @ >r hex
  0 begin dup 8 < while                  \ address n
    dup zeros-at = if ." ::" zeros + else
      2dup 2* + net-w@ 0 .r  1+
      dup 8 <  over zeros-at <> and if [char] : emit then
    then
  repeat 2drop r> base ! ;

: .quoted ( n -- ) [char] " emit dup pass swap .safe [char] " emit ;
: .rest ( -- ) \ of a fact that we do not know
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
: skip-fact ( -- )
  place skip-name 8 + to place  next-w pass drop ;
: room-fact? ( -- flag ) place skip-name check-place net-w@ kind-room = ;
: .facts ( n text length -- ) \ with the text above, if there are any
  false 3 pick 0 ?do                     \ n text length shown?
    room-fact? if skip-fact else
      dup 0= if cr 2 pick 2 pick type then  drop true  .fact
    then
  loop 2drop 2drop ;

\ ---- The command

0 value wanted-kind  0 value wanted-server
create back-name 32 allot
\ The name that belongs to an address is found with a name made of the address, which has the
\ numbers in reverse order.
: name-of-address ( address -- text length )
  0 back-name c!
  4 0 do
    dup 255 and n>text back-name append-text  [char] . back-name append-char  8 rshift
  loop drop
  s" in-addr.arpa" back-name append-text  back-name count ;

: header-w ( offset -- n ) dns-start + net-w@ ;
: .outcome ( -- )
  2 header-w 15 and case
    0 of 6 header-w 0= if cr ." nothing of this kind is known about that name" then endof
    3 of cr ." there is no such name" endof
    5 of cr ." the name server refuses to answer" endof
    cr ." the name server reports problem " dup 0 .r
  endcase ;
: .answer ( -- )
  .outcome
  dns-start 12 + to place
  4 header-w 0 ?do place skip-name 4 + check-place to place loop
  6 header-w s" answer:" .facts
  8 header-w s" responsible for this name:" .facts
  10 header-w s" also:" .facts
  2 header-w $200 and if cr ." There is more, but it does not fit in one message." then
  cr ." from " dns-server .address ."  in " dns-ms 0 .r ."  ms" cr ;
: show-answer ( text length kind server -- )
  to dns-server make-question
  \ Old name servers send 512 bytes at most, unless we say that we have room for more.
  1 dns-message 10 + net-w!
  0 dns-place c!  kind-room dns-place 1+ net-w!  1232 dns-place 3 + net-w!
  dns-place 5 + 6 erase  11 +to dns-place
  ask-server .answer ;

: server-option ( -- ) \ "@" and the name of one, if that comes next
  >in @ parse-name                       \ before text length
  dup if over c@ [char] @ = else false then
  if 1 /string find-address to wanted-server drop else 2drop >in ! then ;
: kind-option ( -- ) \ what is no kind is the next command
  >in @ parse-name find-kind if to wanted-kind drop else >in ! then ;
: read-and-dig ( "name" "kind" "@server" -- )
  need-network  name-server to wanted-server
  server-option  host-name
  2dup text>address if nip nip name-of-address 12 else 1 then to wanted-kind
  server-option kind-option server-option
  wanted-server 0= abort" there is no name server"
  wanted-kind wanted-server ['] show-answer with-dns ;
: dig ( "name" "kind" "@server" -- )
  base @ >r decimal  ['] read-and-dig catch  r> base ! throw ;

public dig
system-words public net-words
forth
