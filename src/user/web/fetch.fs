\ Getting a page or a file from a web server, for the page viewer and for DOWNLOAD. The window has to be drawn
\ meanwhile, so this never waits. In each frame, it goes on as far as it can in a few milliseconds.

\ The answer of the server arrives in memory of its own, as the links of the page that is shown still point
\ into the old one. Then the two change places.
262144 value answer-room                 \ how much fits into it now
262144 value most-answer                 \ the longest answer, for which ANSWER-ROOM can grow
64 constant answer-end                   \ zeros behind it, so that looking for the end of something can
                                         \ go a little too far
0 value raw  0 value raw-length          \ the new answer
0 value shown-raw  0 value shown-length  \ that of the page that is shown
false value raw-cut                      \ whether there was more
0 value raw-body                         \ where the page begins, after what is about it
: new-raw ( -- address ) answer-room 4096 / 1+ pages dup 0= abort" there is not enough memory" ;
: need-raw ( -- ) raw 0= if new-raw to raw then  0 to raw-length  false to raw-cut ;
: grow-raw { | old old-pages -- }
  raw to old  answer-room 4096 / 1+ to old-pages
  answer-room 2* most-answer min to answer-room  new-raw to raw
  old raw raw-length move  old old-pages free-pages ;
: show-raw ( -- ) \ from now on, this is the page that is shown
  shown-raw raw to shown-raw to raw  raw-length to shown-length ;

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

\ ---- The steps. Each returns false if it has to be tried again.

0 enum: fetch-nothing fetch-address fetch-connection fetch-answer
fetch-nothing value fetch-step
0 value server-address
0 value connection                       \ or 0
false value raw-ended                    \ whether all of it has come
0 value fetch-since                      \ when something has happened

: end-fetch ( -- ) \ also before it is done
  fetch-nothing to fetch-step  connection ?dup if 0 to connection close-tcp then ;
: begin-fetch ( -- ) \ of WEB-TARGET
  end-fetch  need-raw  write-request
  fetch-address to fetch-step  uptime to fetch-since ;

: find-server ( -- done? )
  target-server drop try-address dup if swap to server-address  fetch-connection to fetch-step then ;
: open-connection ( -- done? )
  connection 0= if
    server-address target-server nip nip try-open 0= if false exit then to connection then
  connection connected? dup if
    web-request field-text connection send-tcp  fetch-answer to fetch-step then ;
: keep-part { text length | room -- }
  begin raw-length length + answer-room >  answer-room most-answer < and while grow-raw repeat
  answer-room raw-length - to room
  length room > to raw-cut  length room min to length
  text raw raw-length + length move  length +to raw-length ;
: receive-part ( -- done? )
  0 connection receive-tcp 0= if false exit then
  dup 0= to raw-ended  keep-part
  raw-ended raw-cut or if end-fetch  raw raw-length + answer-end erase then  true ;
: next-step ( -- done? )
  fetch-step case
    fetch-address of find-server endof
    fetch-connection of open-connection endof
    fetch-answer of receive-part endof
    true swap                            \ nothing is left to do
  endcase ;

5 constant fetch-ms                      \ in one frame
500 constant hurry-ms
\ The network itself reports a server that cannot be reached, but that takes longer.
: patience ( -- ms ) fetch-step fetch-answer = if 15000 else 60000 then ;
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

\ ---- The first part of the answer

\ What comes before the page: a line with a number that says how it went, and lines with a
\ name, a colon and a text. An empty line ends it.
0 value web-code
: wrong-answer ( flag -- ) abort" the server sent something that is not a page" ;
: raw-line ( address -- address length next ) \ without the line end
  dup raw raw-length + over - 10 first-of  2dup + 1+ ;
: read-head ( -- )
  raw raw-length s" HTTP/" starts? 0= raw-length 12 < or wrong-answer
  raw 9 + 3 digits to web-code
  raw begin raw-line >r trim nip r> swap while
    dup raw raw-length + >= wrong-answer
  repeat to raw-body
  raw-body raw raw-length + > wrong-answer ;
: head-line { name length | place -- text length } \ what the server says about this; can be empty
  raw to place
  begin place raw-body < while
    place raw-line to place
    [char] : split name length text= if trim exit then 2drop
  repeat s" " ;

: moved? ( -- flag ) \ whether the page is at another address
  web-code 301 304 within  web-code 307 309 within or ;
\ Going on when an answer is there. A page can lead to another address, and that one again.
6 constant max-moves
0 value moves
: follow-move ( -- )
  1 +to moves  moves max-moves =
  abort" that page leads from one address to another without an end"
  web-target field-text web-base set-field
  s" location" head-line dup 0= wrong-answer follow-link  begin-fetch ;
