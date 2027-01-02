\ Getting a page or a file from a web server. A window that uses this has to be drawn meanwhile, so it never
\ waits. In each frame, it goes on as far as it can in a few milliseconds.

262144 constant first-room
0 value most-answer                      \ How long an answer can be. 0 leaves that to the free memory.
64 constant answer-end                   \ zeros behind it, so that looking for the end of something can
                                         \ go a little too far
0 value raw  0 value raw-length          \ the answer
0 value raw-room                         \ how much fits there now
0 value answer-limit                     \ and how much it can become
false value raw-cut                      \ whether there was more
0 value raw-body                         \ where the page begins, after what is about it
false value head-seen                    \ whether all that is about it has come
0 value whole-length                     \ of the answer, if the server has said it, or 0
\ A server could send data without an end, so a quarter of the free memory has to be enough.
: set-limit ( -- ) most-answer ?dup 0= if pages-free 1024 * then to answer-limit ;
: need-raw ( -- )
  raw 0= if
    first-room 4096 / 1+ pages dup 0= abort" there is not enough memory"  to raw  first-room to raw-room then
  0 to raw-length  false to raw-cut  false to head-seen  0 to whole-length  set-limit ;
: grow-raw { | old old-room wanted -- }
  raw to old  raw-room to old-room
  old-room 2* answer-limit min to wanted
  wanted 4096 / 1+ pages dup 0= abort" there is not enough memory"  to raw  wanted to raw-room
  old raw raw-length move  old old-room 4096 / 1+ free-pages ;

1200 constant max-request
false value any-kind?                    \ whether it can be something else than a text
create crlf 13 c, 10 c, align
max-request field: web-request
: say-line ( text length -- ) web-request add-to  crlf 2 web-request add-to ;
: write-request ( -- ) \ for the page WEB-TARGET
  web-target field-text split-url
  \ With version 1.0, the server ends the connection after the page.
  web-request clear-field
  s" GET " web-request add-to  url-path url-path-length web-request add-to  s"  HTTP/1.0" say-line
  s" Host: " web-request add-to  url-host url-host-length say-line
  s" User-Agent: text-viewer/1.0" say-line
  any-kind? if s" Accept: */*" else s" Accept: text/html, text/plain" then say-line  s" " say-line ;
: target-server ( -- text length port ) web-target field-text split-url url-server ;

\ ---- The first part of the answer

\ What comes before the page: a line with a number that says how it went, and lines with a
\ name, a colon and a text. An empty line ends it.
0 value web-code
: wrong-answer ( flag -- ) abort" the server sent something that is not a page" ;
: raw-line ( address -- address length next ) \ without the line end
  dup raw raw-length + over - 10 first-of  2dup + 1+ ;
: head-end { | end -- address | 0 } \ where the page begins, or 0 if that has not come yet
  raw raw-length + to end
  raw begin raw-line >r trim nip r> swap while dup end >= if drop 0 exit then repeat
  dup end > if drop 0 then ;
: read-head ( -- )
  raw raw-length s" HTTP/" starts? 0= raw-length 12 < or wrong-answer
  raw 9 + 3 digits to web-code
  head-end dup 0= wrong-answer to raw-body ;
: head-line { name length | place -- text length } \ what the server says about this; can be empty
  raw to place
  begin place raw-body < while
    place raw-line to place
    [char] : split name length text= if trim exit then 2drop
  repeat s" " ;

\ Some servers do not end the connection, or not as TLS requires it. So the length counts, if there is one.
65536 constant most-head                 \ Looking for the end again and again in more than this would take too long.
: look-at-head ( -- )
  head-seen raw-length most-head > or if exit then
  head-end dup 0= if drop exit then to raw-body  true to head-seen
  s" content-length" head-line whole-number if raw-body raw - + to whole-length then ;
: all-there? ( -- flag ) look-at-head  whole-length 0<> raw-length whole-length >= and ;

\ ---- The steps. Each returns false if it has to be tried again.

0 enum: fetch-nothing fetch-address fetch-connection fetch-encryption fetch-answer
fetch-nothing value fetch-step
0 value server-address
0 value connection                       \ or 0
0 value secure-connection                \ the encrypted one that uses it, or 0
false value raw-ended                    \ whether all of it has come
0 value fetch-since                      \ when something has happened

: end-fetch ( -- ) \ also before it is done
  fetch-nothing to fetch-step  connection secure-connection  0 to connection  0 to secure-connection
  ?dup if close-tls drop else ?dup if close-tcp then then ;
: begin-fetch ( -- ) \ of WEB-TARGET
  end-fetch  need-raw  write-request
  fetch-address to fetch-step  uptime to fetch-since ;

: find-server ( -- done? )
  target-server drop try-address dup if swap to server-address  fetch-connection to fetch-step then ;
: open-connection ( -- done? )
  connection 0= if
    server-address target-server nip nip try-open 0= if false exit then to connection then
  connection connected? dup 0= if exit then
  target-server drop url-secure? if
    connection start-tls to secure-connection  fetch-encryption to fetch-step
  else 2drop  web-request field-text connection send-tcp  fetch-answer to fetch-step then ;
\ The request is only sent when it is certain who the server is. Otherwise this causes an error.
: begin-encryption ( -- done? )
  secure-connection tls-ready? dup if
    web-request field-text secure-connection send-tls  fetch-answer to fetch-step then ;
: keep-part { text length | room -- }
  begin raw-length length + raw-room >  raw-room answer-limit < and while grow-raw repeat
  raw-room answer-limit min raw-length - 0 max to room
  length room > to raw-cut  length room min to length
  text raw raw-length + length move  length +to raw-length ;
: receive-part ( -- done? )
  0 secure-connection if secure-connection receive-tls else connection receive-tcp then 0= if false exit then
  dup 0= to raw-ended  keep-part  raw-ended all-there? or to raw-ended
  raw-ended raw-cut or if end-fetch  raw raw-length + answer-end erase then  true ;
: next-step ( -- done? )
  fetch-step case
    fetch-address of find-server endof
    fetch-connection of open-connection endof
    fetch-encryption of begin-encryption endof
    fetch-answer of receive-part endof
    true swap                            \ nothing is left to do
  endcase ;

5 constant fetch-ms                      \ in one frame
500 constant hurry-ms
\ The network itself reports a server that cannot be reached, but that takes longer.
: patience ( -- ms ) fetch-step fetch-encryption < if 60000 else 15000 then ;
: check-server ( -- ) uptime fetch-since - patience > abort" the server does not answer" ;
: go-on ( -- ) next-step if uptime to fetch-since else check-server 1 ms then ;
\ Goes on, and returns whether the answer is there. While something happens, the next frame should not wait
\ for the usual time.
: fetch-done? ( -- flag )
  uptime { start }
  begin
    go-on
    fetch-step fetch-nothing = if true exit then
  uptime start - fetch-ms >= until
  uptime fetch-since - hurry-ms < if frame-soon then  false ;

\ ---- The answer

: moved? ( -- flag ) \ whether the page is at another address
  web-code 301 304 within  web-code 307 309 within or ;
: body ( -- text length ) \ what comes after that
  raw-body raw raw-length + over - ;

\ Going on when an answer is there. A page can lead to another address, and that one again.
6 constant max-moves
0 value moves
: follow-move ( -- )
  1 +to moves  moves max-moves =
  abort" that page leads from one address to another without an end"
  web-target field-text web-base set-field
  s" location" head-line dup 0= wrong-answer follow-link
  less-secure? abort" that page leads to one without encryption"  begin-fetch ;

export body raw raw-length raw-room raw-cut raw-body most-answer any-kind?
export fetch-step fetch-nothing connection secure-connection
export begin-fetch end-fetch go-on fetch-done? read-head head-line web-code wrong-answer moved? moves follow-move
