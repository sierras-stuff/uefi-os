\ The page viewer: addresses of pages, and getting them from a web server.
\
\ There is no encryption, so only pages with http can be shown, not those with https.

file-words ui-words gui-words
wordlist web-words

\ ---- Addresses. They can be longer than the 255 characters of a counted text, so they are
\ kept in text fields.

500 constant url-size
url-size field: web-url                  \ of the page that is shown
url-size field: web-target               \ of the one that is fetched
url-size field: web-base                 \ of the page that a link is on

: add-to ( text length field -- )
  >r  dup r@ cell+ @ + r@ @ > abort" that address is too long"
  r@ field-text + swap  dup r> cell+ +!  move ;
create one-char 8 allot
: add-char ( char field -- ) swap one-char c!  one-char 1 rot add-to ;

: starts? ( text length start length -- flag )
  rot over < if 2drop drop false exit then  >r r@ swap r> text= ;
: first-of ( text length char -- n ) \ where it is, or the length
  >r 2dup r> scan nip - nip ;
: trim ( text length -- text length ) \ without blanks and line ends around it
  begin dup if over c@ bl <= else false then while 1 /string repeat
  begin dup if 2dup last-char bl <= else false then while 1- repeat ;

\ The parts of an address
0 value url-host  0 value url-host-length            \ with the port
0 value url-path  0 value url-path-length
: bad-url ( flag -- ) abort" that is not the address of a page" ;
: split-url ( text length -- )
  2dup s" https://" starts? abort" that page needs encryption (https), which is missing here"
  2dup s" http://" starts? if 7 /string then
  2dup [char] # first-of nip
  2dup [char] / first-of >r  2dup [char] ? first-of r> min       \ text length host-length
  2 pick to url-host  dup to url-host-length
  /string to url-path-length to url-path
  url-host-length 0= bad-url
  url-host url-host-length bounds do i c@ bl 1+ 127 within 0= bad-url loop ;

: digits ( text length -- n )
  0 -rot bounds ?do
    i c@ [char] 0 - dup 10 u< 0= bad-url  swap 10 * + 65536 min
  loop ;
: url-server ( -- text length port )
  url-host url-host-length 2dup [char] : first-of        \ text length length-of-name
  2dup = if drop 80 exit then
  >r 2dup r@ 1+ /string digits  nip r> swap ;

\ Pages write & as &amp; in links. What a request cannot contain is sent as its code.
: add-code ( char -- )
  [char] % web-target add-char
  dup 4 rshift s" 0123456789ABCDEF" drop + c@ web-target add-char
  15 and s" 0123456789ABCDEF" drop + c@ web-target add-char ;
: add-url ( text length -- )
  begin dup while
    2dup s" &amp;" starts? if [char] & web-target add-char 5 else
      over c@ dup bl < if drop else
        dup bl 1+ 127 within if web-target add-char else add-code then then 1
    then /string
  repeat 2drop ;

: start-target ( -- ) \ with the server of the address that was split
  web-target clear-field  s" http://" web-target add-to
  url-host url-host-length web-target add-to ;
: set-target ( text length -- ) \ a full address, where "http://" can be missing
  trim split-url start-target
  url-path-length 0= if s" /" else url-path c@ [char] / = if s" " else s" /" then then add-url
  url-path url-path-length add-url ;

: other-kind? ( text length -- flag ) \ such as "mailto:"
  2dup [char] : first-of >r
  2dup [char] / first-of >r  2dup [char] ? first-of r> min  r@ swap <  nip nip
  r> 0> and ;
: folder-of ( path length -- path length ) \ up to the last /
  begin dup if 2dup last-char [char] / <> else false then while 1- repeat ;
: follow-link ( text length -- ) \ from the page WEB-BASE
  trim 2dup [char] # first-of nip
  2dup s" http://" starts? >r 2dup s" https://" starts? r> or if set-target exit then
  2dup s" //" starts? if 2 /string set-target exit then
  2dup other-kind? abort" only pages with http can be shown"
  web-base field-text split-url  start-target
  2dup s" /" starts? if add-url exit then
  url-path url-path-length 2dup [char] ? first-of nip            \ link path
  2over s" ?" starts? 0= if 2 pick if folder-of then then
  begin
    2over s" ./" starts? if 2swap 2 /string 2swap true else
    2over s" ../" starts? if 2swap 3 /string 2swap 1- 0 max folder-of  dup 0= if 2drop s" /" then true
    else false then then
  while repeat
  add-url add-url ;

\ ---- Getting a page. There are two places in memory, as the links of the page that is
\ shown are still in one while the next page arrives in the other.

262144 constant web-room
\ One page more, as looking for the end of something can go a little too far.
web-room 4096 / 1+ pages value raw
web-room 4096 / 1+ pages value shown-raw
0 value raw-length
false value raw-cut                      \ whether there was more
0 value raw-body                         \ where the page begins, after what is about it
false value web-stop                     \ the user does not want to wait any more
15000 constant web-patience

create crlf 13 c, 10 c, align
1200 field: web-request
: ask ( text length -- ) web-request add-to ;
: open-page ( -- connection )
  web-target field-text split-url
  \ With version 1.0, the server ends the connection after the page.
  web-request clear-field
  s" GET " ask  url-path url-path-length ask  s"  HTTP/1.0" ask  crlf 2 ask
  s" Host: " ask  url-host url-host-length ask  crlf 2 ask
  s" User-Agent: text-viewer/1.0" ask  crlf 2 ask
  s" Accept: text/html, text/plain" ask  crlf 2 ask  crlf 2 ask
  url-server >r find-address r> open-tcp ;

: keep-part ( text length -- )
  dup web-room raw-length - > if true to raw-cut then
  web-room raw-length - min  tuck raw raw-length + swap move  +to raw-length ;
: receive-page ( connection -- )
  0 to raw-length  false to raw-cut  uptime swap         \ since when nothing came
  web-request field-text 2 pick send-tcp
  begin
    web-stop abort" stopped"
    200 over receive-tcp if
      dup 0= if 2drop 2drop exit then
      keep-part  nip uptime swap
    else over uptime swap - web-patience > abort" the server does not answer" then
  raw-cut until 2drop ;
: fetch-once ( -- ) open-page  dup >r ['] receive-page catch  r> close-tcp  throw ;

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
: head-line ( name length -- text length ) \ what the server says about this; can be empty
  raw begin dup raw-body < while
    raw-line >r                          \ name length line length
    2dup [char] : first-of 2 pick swap                   \ … line n
    5 pick 5 pick text= if [char] : scan 1 /string trim 2swap 2drop r> drop exit then
    2drop r>
  repeat drop 2drop s" " ;

: moved? ( -- flag ) \ whether the page is at another address
  web-code 301 304 within  web-code 307 309 within or ;
: fetch ( -- )
  6 0 do
    fetch-once read-head
    moved? 0= if unloop exit then
    web-target field-text web-base set-field
    s" location" head-line dup 0= wrong-answer follow-link
  loop true abort" that page leads from one address to another without an end" ;
