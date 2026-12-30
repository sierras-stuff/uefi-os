\ DHCP: asks the network for an address. It is valid for a limited time. When half of that is over,
\ the next use of the network asks to keep it.

0 value dhcp-socket
0 value dhcp-server
0 value dhcp-number                      \ is in all messages that belong together
0 value offered-address
0 value renew-at  0 value lease-end      \ in the time of UPTIME; 0 if there is no end
300 constant dhcp-bytes
create dhcp-message dhcp-bytes allot
$63825363 constant dhcp-mark

\ An option is a number, the length of what follows, and that.
: put-option-c ( n option -- ) put-c 1 put-c put-c ;
: put-option-l ( n option -- ) put-c 4 put-c put-l ;
: start-dhcp ( kind -- )
  dhcp-message dhcp-bytes erase  dhcp-message put-at
  $01010600 put-l                        \ a question, on Ethernet
  dhcp-number put-l  0 put-w
  $8000 put-w                            \ answer to all computers, as there may be no address yet
  our-address put-l  12 put-zeros        \ others fill in the three addresses after this one
  our-mac put-mac  202 put-zeros
  dhcp-mark put-l
  53 put-option-c                        \ the kind of the message
  55 put-c 4 put-c 1 put-c 3 put-c 6 put-c 51 put-c ;    \ what the OS wants to know
: send-dhcp ( -- ) \ to everybody
  255 put-c  dhcp-message dhcp-bytes all-addresses 67 dhcp-socket all-macs send-message ;

\ Reading an answer. It has fixed parts, and then options: a number, a length, the content.
0 value answer  0 value answer-end
: option { number | at length -- address length true | false }
  answer 240 + to at
  begin at answer-end < while
    at c@ 255 = if false exit then
    at c@ 0= if 1 +to at else
      at 1+ c@ to length
      at c@ number = if
        at 2 + length  2dup + answer-end > if 2drop false else true then exit then
      length 2 + +to at
    then
  repeat false ;
: option-l ( number -- n | 0 )
  option if 4 < if drop 0 else net-l@ then else 0 then ;
: right-answer? { kind -- flag }
  answer-end answer - 240 < if false exit then
  answer c@ 2 =  answer 4 + net-l@ dhcp-number = and  answer 236 + net-l@ dhcp-mark = and
  0= if false exit then
  53 option if 1 = swap c@ kind = and else false then ;
: await-dhcp { kind ms | end -- flag }
  uptime ms + to end
  begin end uptime - dup 0> while
    dhcp-socket receive-udp if
      2drop over + to answer-end to answer
      kind right-answer? if true exit then
    then
  repeat drop false ;

: accept-lease ( -- )
  answer 16 + net-l@ to our-address
  1 option-l to our-mask  3 option-l to gateway  6 option-l to name-server
  54 option-l to dhcp-server
  51 option-l { seconds }
  seconds 0=  seconds $ffffffff = or if 0 to renew-at 0 to lease-end exit then
  seconds 500 * uptime + to renew-at  seconds 1000 * uptime + to lease-end ;

1 constant dhcp-discover  2 constant dhcp-offer  3 constant dhcp-request  5 constant dhcp-yes
: send-discover ( -- ) alone dhcp-discover start-dhcp send-dhcp ;
: send-request ( -- ) \ for the address that a server has offered
  alone dhcp-request start-dhcp
  offered-address 50 put-option-l  dhcp-server 54 put-option-l  send-dhcp ;
: send-renewal ( -- ) alone dhcp-request start-dhcp send-dhcp ;
: ask-for-address { ms -- done? }
  random to dhcp-number
  send-discover  dhcp-offer ms await-dhcp 0= if false exit then
  answer 16 + net-l@ to offered-address  54 option-l to dhcp-server
  send-request  dhcp-yes ms await-dhcp dup if accept-lease then ;
: new-address ( -- )
  0 to our-address
  1000 3 0 do dup ask-for-address if drop unloop exit then 2* loop drop
  true abort" the network gave us no address; see use-address" ;
: renew-address ( -- )
  uptime 60000 + to renew-at             \ when to try again if this fails
  random to dhcp-number  send-renewal
  dhcp-yes 1000 await-dhcp if accept-lease then ;

: with-dhcp ( xt -- ) \ with a socket for it
  68 open-udp to dhcp-socket  catch  dhcp-socket close-udp  throw ;
: lease-over? ( -- flag ) lease-end 0<>  uptime lease-end > and ;
: renew-time? ( -- flag ) renew-at 0<>  uptime renew-at > and ;
: need-address ( -- )
  lease-over? if 0 to our-address then
  our-address 0= if ['] new-address with-dhcp exit then
  renew-time? if ['] renew-address with-dhcp then ;
