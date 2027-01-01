\ IP packets, and ICMP, here only for PING.

\ The checksum of all these protocols: the sum of all 16-bit numbers, where what does not
\ fit is added again, inverted. The order of the bytes makes no difference for this.
\ Over data that has the right checksum in it, the result is 0.
: add-up { n address length -- n }
  length 1 and if -1 +to length  address length + c@ +to n then
  address length bounds ?do i w@ +to n 2 +loop n ;
: finish-sum ( n -- checksum )
  begin dup 16 rshift ?dup while swap $ffff and + repeat $ffff xor ;
: net-checksum ( address length -- checksum ) 0 -rot add-up finish-sum ;

\ The header of a packet
structure
  c: ip-version                          \ and in the lower half the size of the header
  c: ip-service
  w: ip-length                           \ with the header
  w: ip-number
  w: ip-part                             \ for packets that were split
  c: ip-life                             \ how many computers may pass it on
  c: ip-protocol
  w: ip-checksum
  l: ip-from
  l: ip-to
end-structure ip-header
1 constant protocol-icmp   17 constant protocol-udp   6 constant protocol-tcp
1480 constant max-ip-data

: packet  ( -- address ) frame frame-header + ;        \ the one that is put together
: ip-data ( -- address ) packet ip-header + ;
0 value packet-number

: start-packet { address protocol mac -- } \ the data comes next, with PUT- words
  packet-number 1+ $ffff and to packet-number
  mac kind-ip start-frame
  $45 put-c  0 put-c  0 put-w            \ version 4 and 5 cells of header; no length yet
  packet-number put-w  $4000 put-w       \ do not split it
  64 put-c  protocol put-c  0 put-w      \ no checksum yet
  our-address put-l  address put-l ;
: send-packet ( -- )
  packet put-length packet ip-length net-w!
  packet ip-header net-checksum packet ip-checksum w!
  send-put ;

\ The packet that has arrived
0 value from-mac  0 value from-address  0 value to-address
0 value in-packet  0 value in-data  0 value in-length

: for-us? ( address -- flag )
  dup our-address =  over all-addresses = or
  swap our-address our-mask invert $ffffffff and or = or       \ all computers in this network
  our-address 0= or ;                    \ then the OS waits for one
\ Returns the protocol, or 0 if the OS has no use for the packet.
: open-packet { start length | header -- protocol | 0 }
  start to in-packet
  length ip-header < if 0 exit then
  start c@ 4 rshift 4 <> if 0 exit then
  start c@ 15 and 4 * to header
  header ip-header <  header start ip-length net-w@ > or
  start ip-length net-w@ length > or if 0 exit then
  start header net-checksum if 0 exit then
  start ip-part net-w@ $3fff and if 0 exit then            \ one part of a packet
  start ip-to net-l@ to to-address  to-address for-us? 0= if 0 exit then
  start header + to in-data  start ip-length net-w@ header - to in-length
  start ip-from net-l@ to from-address
  start ip-protocol c@ ;

\ UDP and TCP have a checksum that is also over the addresses, the protocol and the length.
: swap-bytes ( n -- n ) dup 8 rshift 255 and swap 255 and 8 lshift or ;
: data-sum { start data length protocol -- checksum }
  length swap-bytes protocol swap-bytes +
  start ip-from 8 add-up  data length add-up  finish-sum ;
: put-sum ( protocol -- checksum ) >r packet ip-data dup put-length r> data-sum ;  \ of what was put

\ ---- ICMP. A question for an echo has a number that is in the answer, too.

8 constant echo-question
$464f constant echo-name                 \ whose question it is: that of the OS
3000 constant echo-kept-ms               \ how long the server knows when one was sent
structure
  cell: echo-asked                       \ the number of the question
  cell: echo-sent
  cell: echo-arrived                     \ when that was, or 0
end-structure echo-size
8 echo-size table: nth-echo
0 value echo-number
: echo-for { number -- echo | 0 }
  ['] nth-echo room-of 0 do i nth-echo echo-asked @ number = if i nth-echo unloop exit then loop 0 ;
: new-echo ( -- echo )
  ['] nth-echo room-of 0 do i nth-echo echo-sent @ uptime echo-kept-ms - < if i nth-echo unloop exit then loop
  ['] nth-echo another-entry ;
: note-answer ( number -- )
  echo-for ?dup if uptime 1 max swap echo-arrived ! then ;

: finish-echo ( -- )
  ip-data dup put-length net-checksum ip-data 2 + w!  send-packet ;
: send-echo ( mac address -- number )
  protocol-icmp rot start-packet
  echo-number 1+ $ffff and to echo-number
  echo-question put-c 0 put-c  0 put-w  echo-name put-w  echo-number put-w  32 put-zeros
  finish-echo
  echo-number new-echo { echo }
  echo-number echo echo-asked !  uptime echo echo-sent !  0 echo echo-arrived ! ;
: answer-echo ( -- )
  in-length max-ip-data > if exit then
  from-address protocol-icmp from-mac start-packet
  0 put-l                                \ the kind of an answer, and no checksum yet
  in-data in-length 4 /string put-bytes  finish-echo ;
: handle-icmp ( -- )
  in-length 8 <  to-address our-address <> or if exit then
  in-data in-length net-checksum if exit then
  in-data c@ echo-question = if answer-echo exit then
  in-data c@ 0=  in-data 4 + net-w@ echo-name = and if
    in-data 6 + net-w@ note-answer then ;

: echo-time { number | echo -- ms } \ how long the answer took
  number echo-for to echo
  echo if echo echo-arrived @ 0= else true then if later then
  echo echo-arrived @ echo echo-sent @ - 0 max ;
