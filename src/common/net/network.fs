\ The network for programs. These words send requests to its server, and make them again until they are done
\ (requests.fs). They work in the kernel and in processes.

\ ---- Requests

create request-buffer mail-size allot    \ one for all tasks, so only POST-REQUEST uses it
: post-request ( i*x n text length kind -- message ) \ with N numbers and a text
  alone { n text length kind | size }
  n cells length + to size
  size mail-size > abort" that text is too long"
  text request-buffer n cells + length move
  begin n while  -1 +to n  n cells request-buffer + !  repeat
  request-buffer size kind network-server true post-message ;
: ask-network ( i*x n text length kind -- text length n ) post-request await-answer ;
: no-data ( -- text length ) request-buffer 0 ;

\ Whether to ask again, and otherwise the answer
: later? ( text length n -- true | text length n false )
  dup later-code = if 2drop drop true else false then ;
: only-number ( text length n -- n ) nip nip ;
: number? ( text length n -- n true | false ) later? if false else only-number true then ;
\ Between two requests that are the same
30000 constant network-patience
: wait-more ( start -- )
  uptime swap - network-patience > abort" the network does not answer"  1 ms ;

\ ---- The address of the OS, and those of others

: need-network ( -- )
  uptime { start }
  begin 0 no-data net-need ask-network later? while start wait-more repeat  only-number drop ;
\ Without DHCP: the address of the OS, which bits are common to its network, who passes on what is
\ for other networks, and who knows names. The last two can be 0.
: use-address ( address mask gateway name-server -- )
  4 no-data net-place ask-network  only-number drop ;
: network-status ( -- address mask gateway name-server mac ) \ The last is the place of six bytes.
  uptime { start | numbers }
  begin 0 no-data net-status ask-network later? while start wait-more repeat
  2drop to numbers
  4 0 do numbers i cells + @ loop  numbers 32 + ;

: try-address ( text length -- address true | false ) \ does not wait
  2dup text>address if nip nip true exit then  0 -rot net-look-up ask-network number? ;
: find-address ( text length -- address )
  uptime { text length start } begin text length try-address 0= while start wait-more repeat ;
\ What a name server says, as it came, and how many ms that took. The kind is a number, see dig.fs.
: query-names ( name length kind server -- text length ms )
  uptime { name length kind server start }
  begin server kind 2 name length net-query ask-network later? while start wait-more repeat ;

: send-echo ( address -- number )
  uptime { address start }
  begin address 1 no-data net-echo ask-network later? while start wait-more repeat  only-number ;
1000 constant echo-patience
: echo ( address -- ms true | false )
  send-echo uptime { number start }
  begin number 1 no-data net-echoed ask-network later? while
    uptime start - echo-patience > if false exit then  1 ms
  repeat  only-number true ;

\ ---- Texts that have arrived. They are kept here for each socket and connection, until the next one.

structure
  cell: held-handle                      \ or 0
  cell: held-text                        \ a page
  cell: held-length
  cell: held-before                      \ how much of a connection was read before this
end-structure held-size
max-handles held-size table: nth-held
\ The place can still have the page of a handle that was never closed. It may be one of the kernel, of which
\ a process has a copy, so it is not freed here.
: begin-holding { handle | held -- handle }
  1 pages dup 0= abort" there is not enough memory"
  handle handle-place max-handles 1- min nth-held to held
  held held-size erase  held held-text !  handle held held-handle !  handle ;
: held-by { handle | held -- held | 0 }
  handle handle-place dup max-handles < if nth-held else drop 0 nth-held then to held
  held held-handle @ handle =  handle 0<> and if held else 0 then ;
: end-holding ( held -- ) dup held-text @ 1 free-pages  0 swap held-handle ! ;
: hold ( text length held -- text length ) \ a copy, as the answer of the server does not stay
  { text length held }
  text held held-text @ length move  length held held-length !  held held-text @ length ;

\ ---- Messages. A socket collects those that arrive for its port. Close it at the end, also after an
\ error, or it stays open.

: check-socket ( handle -- held ) held-by dup 0= abort" that socket is not open" ;
: open-udp ( port -- socket ) \ or 0 for any port
  1 no-data net-open-udp ask-network only-number begin-holding ;
: close-udp ( socket -- )
  dup check-socket end-holding  1 no-data net-close-udp ask-network only-number drop ;
: send-udp ( text length address port socket -- )
  uptime { text length address port socket start }
  length max-message u> abort" that is too long for one message"
  begin address port socket 3 text length net-send-udp ask-network later? while
    start wait-more
  repeat  only-number drop ;
\ The text stays there until the next RECEIVE-UDP or CLOSE-UDP.
: receive-udp ( ms socket -- text length address port true | false )
  dup check-socket  rot uptime + { socket held end | text length }
  begin socket 1 no-data net-receive-udp ask-network later? while
    uptime end < 0= if false exit then  1 ms
  repeat
  drop held hold to length to text
  text 16 + length 16 -  text @  text cell+ @  true ;

\ ---- Connections

: check-connection ( handle -- held ) held-by dup 0= abort" that connection is not open" ;
: close-tcp ( connection -- )
  dup check-connection end-holding  1 no-data net-close-tcp ask-network only-number drop ;
\ TRY-OPEN and CONNECTED? do not wait. The connection has to be closed also if CONNECTED? causes an error.
: try-open ( address port -- connection true | false )
  2 no-data net-open-tcp ask-network number? if begin-holding true else false then ;
: connected? ( connection -- flag ) 1 no-data net-opened ask-network later? if false else 2drop drop true then ;
: await-connection ( connection -- ) begin dup connected? 0= while 1 ms repeat drop ;
: open-tcp ( address port -- connection )
  uptime { address port start | connection }
  begin address port try-open 0= while start wait-more repeat to connection
  connection ['] await-connection catch ?dup if connection close-tcp throw then
  connection ;

\ This waits as long as the other side takes nothing.
: send-part { text length connection -- count }
  begin connection 1 text length max-chunk min net-send-tcp ask-network later? while 1 ms repeat
  only-number ;
: send-tcp ( text length connection -- )
  dup check-connection drop  { text length connection }
  begin
    text length connection send-part
    dup +to text  negate +to length
  length 0= until ;
\ The text stays where it is until the next RECEIVE-TCP or CLOSE-TCP. If its length is 0, the
\ other side has ended. With 0 ms, this does not wait.
: receive-tcp ( ms connection -- text length true | false )
  dup check-connection  rot uptime + { connection held end }
  held held-length @ held held-before +!  0 held held-length !
  begin connection held held-before @ 2 no-data net-receive-tcp ask-network later? while
    uptime end < 0= if false exit then  1 ms
  repeat
  drop held hold true ;

export need-network use-address find-address try-address text>address .address
export open-udp close-udp send-udp receive-udp
export open-tcp try-open connected? close-tcp send-tcp receive-tcp
