\ TCP: connections as programs use them. The words with the names that all can use are in
\ network.fs.

\ ---- Beginning

: port-used? { port -- flag }
  max-connections 0 do
    i connection to tcp  phase @ 0<> near-port @ port = and if true exit then
  loop false ;
: free-near-port ( -- port )
  begin random 16384 mod 49152 + dup port-used? while drop repeat ;
: in-phase { wanted -- connection | 0 }
  max-connections 0 do i connection to tcp  phase @ wanted = if tcp exit then loop 0 ;
: new-connection ( address port mac -- connection )
  undisturbed { address port mac | near new }
  port 1 65536 within 0= abort" a port is a number up to 65535"
  free-near-port to near
  unused in-phase ?dup 0= if lingering in-phase then to new
  new 0= abort" too many connections are open"
  ring-pages pages dup 0= abort" there is no memory for a connection"
  new to tcp  tcp connection-size erase  rings !
  near near-port !  mac far-mac move-mac  port far-port !  address far-address !
  random dup confirmed !  dup send-next !  1 seq+ dup sent-end !  put-end !
  1000 patience !  uptime 1 max due !
  asking phase !  new ;

: check-connection ( connection -- ) \ and sets TCP to it, so this is used after ALONE
  to tcp  phase @ unused =  phase @ lingering = or  closing @ or
  abort" that connection is not open" ;
: explain ( -- )
  broken @ dup refused = abort" nothing listens at that port"
  dup no-answer = abort" that computer does not answer"
  cut-off = abort" the other side has cut the connection off" ;

\ What was sent before still arrives. The task of the network does the rest.
: close-tcp ( connection -- )
  alone check-connection  true closing !
  phase @ connected <> if release-connection then ;

: answered? ( connection -- connection flag ) alone dup to tcp  phase @ asking <> ;
: check-answer ( connection -- connection ) alone dup check-connection explain ;
: await-connection ( connection -- connection )
  begin ['] answered? 1000 wait-until until  check-answer ;
: connect ( address port -- connection )
  over all-addresses = abort" that is not the address of one computer"
  over mac-for new-connection
  ['] await-connection catch ?dup if swap close-tcp throw then ;

\ ---- Sending

: put-text ( text length connection -- n ) \ as much as there is room for
  alone check-connection explain { text length }
  ring-size put-end @ confirmed @ seq- - length min to length
  text length put-end @ send-ring into-ring  put-end @ length seq+ put-end !  length ;
\ This waits as long as the other side takes nothing.
: send-text ( text length connection -- )
  >r begin
    2dup r@ put-text /string
  dup while wait-turn repeat r> drop 2drop ;

\ ---- Receiving

: unread ( -- n ) receive-next @ taken @ seq-  they-ended @ if 1- then ;
: let-go ( connection -- ) \ of what the program has read
  alone check-connection  taken @ held @ seq+ taken !  0 held ! ;
: readable? ( connection -- connection flag )
  alone dup check-connection  unread 0<> they-ended @ or broken @ 0<> or ;
: take-text ( connection -- text length )
  alone check-connection
  unread 0= if they-ended @ 0= if explain then then
  unread taken @ receive-ring ring-part  dup held ! ;

\ The text stays where it is until the next RECEIVE-TCP or CLOSE-TCP. If its length is 0, the
\ other side has ended.
: receive-tcp ( ms connection -- text length true | false )
  dup let-go
  swap ['] readable? swap wait-until if take-text true else drop false then ;
