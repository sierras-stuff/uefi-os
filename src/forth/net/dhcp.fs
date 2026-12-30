\ DHCP: asks the network for an address. We have it for a limited time, and ask to keep it
\ when half of that is over, if somebody uses the network then.

0 value dhcp-socket
0 value dhcp-server
0 value dhcp-number                      \ is in all messages that belong together
0 value offered-address
0 value renew-at  0 value lease-end      \ in the time of UPTIME; 0 if there is no end
300 constant dhcp-bytes
create dhcp-message dhcp-bytes allot
0 value dhcp-place
$63825363 constant dhcp-mark

: put-c ( n -- ) dhcp-place c!  1 +to dhcp-place ;
: put-l ( n -- ) dhcp-place net-l!  4 +to dhcp-place ;
: start-dhcp ( kind -- )
  dhcp-message dhcp-bytes erase
  $01010600 dhcp-message net-l!          \ a question, on Ethernet
  dhcp-number dhcp-message 4 + net-l!
  $8000 dhcp-message 10 + net-w!         \ answer to everybody, as we have no address yet
  our-mac dhcp-message 28 + move-mac
  dhcp-mark dhcp-message 236 + net-l!  dhcp-message 240 + to dhcp-place
  53 put-c 1 put-c put-c                 \ the kind of the message
  55 put-c 4 put-c 1 put-c 3 put-c 6 put-c 51 put-c ;    \ what we want to know
: send-dhcp ( address mac -- )
  255 put-c  >r >r dhcp-message dhcp-bytes r> 67 dhcp-socket r> send-message ;

\ Reading an answer. It has fixed parts, and then options: a number, a length, the content.
0 value answer  0 value answer-end
: option ( number -- address length true | false )
  answer 240 + begin dup answer-end < while
    dup c@ dup 255 = if 2drop drop false exit then
    0= if 1+ else
      dup 1+ c@ 2 pick 2 pick c@ = if    \ number option length
        over 2 + over + answer-end > if 2drop drop false exit then
        rot drop swap 2 + swap true exit then
      + 2 +
    then
  repeat 2drop false ;
: option-l ( number -- n | 0 )
  option if 4 < if drop 0 else net-l@ then else 0 then ;
: right-answer? ( kind -- flag )
  answer-end answer - 240 < if drop false exit then
  answer c@ 2 =  answer 4 + net-l@ dhcp-number = and  answer 236 + net-l@ dhcp-mark = and
  53 option if 1 = swap c@ else false 0 then              \ kind good? option? kind
  3 pick = and and nip ;
: await-dhcp ( kind ms -- flag )
  uptime + begin dup uptime - dup 0> while               \ kind end ms
    dhcp-socket receive-udp if
      2drop over + to answer-end to answer
      over right-answer? if 2drop true exit then
    then
  repeat 2drop drop false ;

: accept-lease ( -- )
  answer 16 + net-l@ to our-address
  1 option-l to our-mask  3 option-l to gateway  6 option-l to name-server
  54 option-l to dhcp-server
  51 option-l dup 0= over $ffffffff = or if drop 0 to renew-at 0 to lease-end else
    1000 * dup 2/ uptime + to renew-at  uptime + to lease-end then ;

1 constant dhcp-discover  2 constant dhcp-offer  3 constant dhcp-request  5 constant dhcp-yes
: ask-for-address ( ms -- done? )
  random to dhcp-number
  dhcp-discover start-dhcp  all-addresses all-macs send-dhcp
  dhcp-offer over await-dhcp 0= if drop false exit then
  answer 16 + net-l@ to offered-address  54 option-l to dhcp-server
  dhcp-request start-dhcp
  50 put-c 4 put-c offered-address put-l  54 put-c 4 put-c dhcp-server put-l
  all-addresses all-macs send-dhcp
  dhcp-yes swap await-dhcp dup if accept-lease then ;
: new-address ( -- )
  0 to our-address
  1000 3 0 do dup ask-for-address if drop unloop exit then 2* loop drop
  true abort" the network gave us no address; see use-address" ;
: renew-address ( -- )
  uptime 60000 + to renew-at             \ when to try again if this fails
  random to dhcp-number  dhcp-request start-dhcp
  our-address dhcp-message 12 + net-l!
  all-addresses all-macs send-dhcp
  dhcp-yes 1000 await-dhcp if accept-lease then ;

: with-dhcp ( xt -- ) \ with a socket for it
  68 open-udp to dhcp-socket  catch  dhcp-socket close-udp  throw ;
: lease-over? ( -- flag ) lease-end 0<>  uptime lease-end > and ;
: renew-time? ( -- flag ) renew-at 0<>  uptime renew-at > and ;
: need-address ( -- )
  lease-over? if 0 to our-address then
  our-address 0= if ['] new-address with-dhcp exit then
  renew-time? if ['] renew-address with-dhcp then ;
