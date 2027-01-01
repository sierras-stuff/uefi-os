\ TCP: what programs ask for. The words that they use are in common/net/network.fs.

\ ---- Beginning

: port-used? { port -- flag }
  ['] connection room-of 0 do
    i connection to tcp  phase @ 0<> near-port @ port = and if true exit then
  loop false ;
: free-near-port ( -- port )
  begin random 16384 mod 49152 + dup port-used? while drop repeat ;
: in-phase { wanted -- connection | 0 }
  ['] connection room-of 0 do i connection to tcp  phase @ wanted = if tcp exit then loop 0 ;
: new-connection { address port mac | near new -- handle }
  port 1 65536 within 0= abort" a port is a number up to 65535"
  free-near-port to near
  unused in-phase ?dup 0= if lingering in-phase then  ?dup 0= if ['] connection another-entry then to new
  ring-pages pages dup 0= abort" there is no memory for a connection"
  new to tcp  tcp connection-size erase  rings !
  near near-port !  mac far-mac move-mac  port far-port !  address far-address !
  random dup confirmed !  dup send-next !  1 seq+ dup sent-end !  put-end !
  1000 patience !  uptime 1 max due !
  asking phase !  connection-place asker new-handle ;
: open-connection ( address port -- handle )
  over all-addresses = abort" that is not the address of one computer"
  over mac-for new-connection ;

: choose-connection ( handle -- ) \ the one that the words above are about
  for-connection check-handle 0= abort" that connection is not open"
  connection to tcp  closing @ abort" that connection is not open" ;
: explain ( -- )
  broken @ dup refused = abort" nothing listens at that port"
  dup no-answer = abort" that computer does not answer"
  cut-off = abort" the other side has cut the connection off" ;
: check-answer ( handle -- ) choose-connection  phase @ asking = if later then  explain ;

\ What was sent before still arrives. SERVE does the rest. Nobody reads what has come, so there is room again,
\ and the other side does not have to wait for that before it learns of the end.
: end-tcp ( -- )
  true closing !  receive-next @ taken !
  phase @ connected <> if release-connection then ;
: close-connection ( handle -- ) choose-connection end-tcp ;

\ ---- Sending

: put-text { text length handle -- n } \ as much as there is room for
  handle choose-connection explain
  length 0= if 0 exit then
  ring-size put-end @ confirmed @ seq- - length min to length
  length 0= if later then
  text length put-end @ send-ring into-ring  put-end @ length seq+ put-end !  length ;

\ ---- Receiving

\ A request says how much of the text the program has read, from the beginning on. So nothing is lost if the
\ answer does not reach it, for example because of Ctrl-C.
: unread ( -- n ) receive-next @ taken @ seq-  they-ended @ if 1- then ;
: let-go { amount | n -- }
  first-byte @ amount $ffffffff and seq+ taken @ seq- to n
  n 0 unread 1+ within 0= abort" that part of the text is gone"
  taken @ n seq+ taken ! ;
: next-text ( amount handle -- text length ) \ The length is 0 if the other side has ended.
  choose-connection  phase @ asking = if later then  let-go
  unread 0= they-ended @ 0= and if explain later then
  unread mail-size min  taken @ receive-ring ring-part ;
