\ DHCP: asks the network for an address. It is valid for a limited time. When half of that is over,
\ the next use of the network asks to keep it.
\
\ This takes several messages, and the server cannot wait. So each request for something that needs the address
\ goes one step on, if it can, and is made again until there is an address.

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
: dhcp-arrived? { kind -- flag }
  begin dhcp-socket take while
    2drop over + to answer-end to answer
    kind right-answer? if true exit then
  repeat false ;

: accept-lease ( -- )
  answer 16 + net-l@ to our-address
  1 option-l to our-mask  3 option-l to gateway  6 option-l to name-server
  54 option-l to dhcp-server
  51 option-l { seconds }
  seconds 0=  seconds $ffffffff = or if 0 to renew-at 0 to lease-end exit then
  seconds 500 * uptime + to renew-at  seconds 1000 * uptime + to lease-end ;

1 constant dhcp-discover  2 constant dhcp-offer  3 constant dhcp-request  5 constant dhcp-yes
: send-discover ( -- ) dhcp-discover start-dhcp send-dhcp ;
: send-request ( -- ) \ for the address that a server has offered
  dhcp-request start-dhcp
  offered-address 50 put-option-l  dhcp-server 54 put-option-l  send-dhcp ;
: send-renewal ( -- ) dhcp-request start-dhcp send-dhcp ;

0 enum: dhcp-idle dhcp-asking dhcp-requesting dhcp-renewing
dhcp-idle value dhcp-state
0 value dhcp-due                         \ when to give up waiting for an answer
0 value dhcp-tries
3 constant max-dhcp-tries
: wait-dhcp ( ms state -- ) to dhcp-state  uptime + to dhcp-due ;
: dhcp-late? ( -- flag ) uptime dhcp-due > ;
: begin-dhcp ( -- ) 68 for-server open-socket to dhcp-socket  random to dhcp-number  0 to dhcp-tries ;
: end-dhcp ( -- )
  dhcp-state dhcp-idle <> if dhcp-socket close-socket  dhcp-idle to dhcp-state then ;

: dhcp-patience ( -- ms ) 1000 dhcp-tries lshift ;         \ longer each time
: ask-dhcp ( -- )
  dhcp-tries max-dhcp-tries = if end-dhcp  true abort" the network gave no address; see use-address" then
  send-discover  dhcp-patience dhcp-asking wait-dhcp  1 +to dhcp-tries ;
: accept-offer ( -- )
  answer 16 + net-l@ to offered-address  54 option-l to dhcp-server
  send-request  dhcp-due uptime - dhcp-requesting wait-dhcp ;
: start-dhcp-steps ( -- )
  begin-dhcp
  our-address if
    uptime 60000 + to renew-at           \ when to try again if this fails
    send-renewal  1000 dhcp-renewing wait-dhcp
  else ask-dhcp then ;
: continue-dhcp ( -- )
  dhcp-late? uptime dhcp-due - 10000 > and if end-dhcp then \ Nobody has asked for some time.
  dhcp-state case
    dhcp-idle of start-dhcp-steps endof
    dhcp-asking of dhcp-offer dhcp-arrived? if accept-offer else dhcp-late? if ask-dhcp then then endof
    dhcp-requesting of
      dhcp-yes dhcp-arrived? if accept-lease end-dhcp else dhcp-late? if ask-dhcp then then endof
    dhcp-renewing of
      dhcp-yes dhcp-arrived? if accept-lease end-dhcp else dhcp-late? if end-dhcp then then endof
  endcase ;

: lease-over? ( -- flag ) lease-end 0<>  uptime lease-end > and ;
: renew-time? ( -- flag ) renew-at 0<>  uptime renew-at > and ;
: address-fine? ( -- flag ) our-address 0<>  renew-time? 0= and  dhcp-state dhcp-idle = and ;
: need-address ( -- )
  need-card
  lease-over? if 0 to our-address then
  address-fine? if exit then
  continue-dhcp  address-fine? 0= if later then ;
