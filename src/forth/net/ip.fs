\ IP packets, and ICMP, of which we have PING.

\ The checksum of all these protocols: the sum of all 16-bit numbers, where what does not
\ fit is added again, inverted. The order of the bytes makes no difference for this.
\ Over data that has the right checksum in it, the result is 0.
: add-up ( n address length -- n )
  dup 1 and if 1- 2dup + c@ >r rot r> + -rot then
  bounds ?do i w@ + 2 +loop ;
: finish-sum ( n -- checksum )
  begin dup 16 rshift ?dup while swap $ffff and + repeat $ffff xor ;
: net-checksum ( address length -- checksum ) 0 -rot add-up finish-sum ;

\ The header of a packet
 2 offset: ip-length                     \ with the header
 4 offset: ip-number
 6 offset: ip-part                       \ for packets that were split
 8 offset: ip-life                       \ how many computers may pass it on
 9 offset: ip-protocol   1 constant protocol-icmp   17 constant protocol-udp   6 constant protocol-tcp
10 offset: ip-checksum
12 offset: ip-from
16 offset: ip-to
20 constant ip-header
1480 constant max-ip-data

: packet  ( -- address ) frame frame-header + ;        \ the one that we put together
: ip-data ( -- address ) packet ip-header + ;
0 value packet-number

: start-packet ( address protocol mac -- )
  kind-ip start-frame  packet ip-header erase
  $45 packet c!  packet ip-protocol c!  64 packet ip-life c!
  packet-number 1+ $ffff and to packet-number  packet-number packet ip-number net-w!
  $4000 packet ip-part net-w!            \ do not split it
  our-address packet ip-from net-l!  packet ip-to net-l! ;
: send-packet ( length -- ) \ of the data
  ip-header + dup packet ip-length net-w!
  packet ip-header net-checksum packet ip-checksum w!
  frame-header + send-frame ;

\ The packet that has arrived. Only the task of the network uses these.
0 value from-mac  0 value from-address  0 value to-address
0 value in-packet  0 value in-data  0 value in-length

: for-us? ( address -- flag )
  dup our-address =  over all-addresses = or
  swap our-address our-mask invert $ffffffff and or = or       \ everybody in our network
  our-address 0= or ;                    \ then we wait for one
\ Returns the protocol, or 0 if we have no use for the packet.
: open-packet ( packet length -- protocol | 0 )
  over to in-packet
  dup ip-header < if 2drop 0 exit then
  over c@ dup 4 rshift 4 <> swap 15 and 4 * dup ip-header < rot or   \ packet length header bad?
  over 4 pick ip-length net-w@ > or
  3 pick ip-length net-w@ 3 pick > or if 2drop drop 0 exit then
  nip                                    \ packet header
  2dup net-checksum if 2drop 0 exit then
  over ip-part net-w@ $3fff and if 2drop 0 exit then   \ one part of a packet
  over ip-to net-l@ dup to to-address for-us? 0= if 2drop 0 exit then
  2dup + to in-data  over ip-length net-w@ swap - to in-length
  dup ip-from net-l@ to from-address  ip-protocol c@ ;

\ UDP and TCP have a checksum that is also over the addresses, the protocol and the length.
: data-sum ( packet data length protocol -- checksum )
  over swap-bytes swap swap-bytes + >r   \ packet data length
  rot ip-from 8 r> -rot add-up  -rot add-up finish-sum ;

\ ---- ICMP. A question for an echo has a number that is in the answer, too.

8 constant echo-question
$464f constant echo-name                 \ whose question it is: ours
0 value echo-number
0 value echo-arrived                     \ the number of the last answer
0 value echo-time                        \ when that was

: send-echo ( mac address -- )
  alone protocol-icmp rot start-packet
  ip-data 40 erase  echo-question ip-data c!
  echo-name ip-data 4 + net-w!
  echo-number 1+ $ffff and to echo-number  echo-number ip-data 6 + net-w!
  ip-data 40 net-checksum ip-data 2 + w!  40 send-packet ;
: answer-echo ( -- )
  in-length max-ip-data > if exit then
  from-address protocol-icmp from-mac start-packet
  in-data ip-data in-length move  0 ip-data !          \ kind of an answer, no checksum
  in-data 4 + l@ ip-data 4 + l!
  ip-data in-length net-checksum ip-data 2 + w!  in-length send-packet ;
: handle-icmp ( -- )
  in-length 8 <  to-address our-address <> or if exit then
  in-data in-length net-checksum if exit then
  in-data c@ echo-question = if answer-echo exit then
  in-data c@ 0=  in-data 4 + net-w@ echo-name = and if
    in-data 6 + net-w@ to echo-arrived  uptime to echo-time then ;

: echoed? ( -- flag ) echo-arrived echo-number = ;
: echo ( address -- ms true | false )
  dup mac-for swap send-echo  uptime
  ['] echoed? 1000 wait-until if echo-time swap - 0 max true else drop false then ;
