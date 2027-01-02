\ Addresses of pages and files. They can be longer than the 255 characters of a counted text, so
\ they are kept in text fields.

500 constant url-size
url-size field: web-target               \ of what is fetched
url-size field: web-base                 \ of the page that a link is on

: add-to ( text length field -- )
  >r  dup r@ cell+ @ + r@ @ > abort" that address is too long"
  r@ field-text + swap  dup r> cell+ +!  move ;
create one-char 8 allot
: add-char ( char field -- ) swap one-char c!  one-char 1 rot add-to ;

: starts? ( text length start length -- flag )
  rot over < if 2drop drop false exit then  >r r@ swap r> text= ;

\ The parts of an address
0 value url-host  0 value url-host-length            \ with the port
0 value url-path  0 value url-path-length
false value url-secure?                  \ whether it begins with "https://"
: bad-url ( flag -- ) abort" that is not the address of a page" ;
: split-url { text length -- }
  text length s" https://" starts? to url-secure?
  url-secure? if text length 8 /string to length to text then
  url-secure? 0= text length s" http://" starts? and if text length 7 /string to length to text then
  text length [char] # first-of to length
  text length [char] / first-of  text length [char] ? first-of  min to url-host-length
  text to url-host
  text length url-host-length /string to url-path-length to url-path
  url-host-length 0= bad-url
  url-host url-host-length bounds do i c@ bl 1+ 127 within 0= bad-url loop ;

: digits ( text length -- n )
  0 -rot bounds ?do
    i c@ [char] 0 - dup 10 u< 0= bad-url  swap 10 * + 65536 min
  loop ;
: url-server ( -- text length port )
  url-host url-host-length [char] : split 2swap  dup if digits else 2drop url-secure? if 443 else 80 then then ;

\ Pages write & as &amp; in links. What a request cannot contain is sent as its code.
: add-code ( char -- )
  [char] % web-target add-char
  dup 4 rshift s" 0123456789ABCDEF" drop + c@ web-target add-char
  15 and s" 0123456789ABCDEF" drop + c@ web-target add-char ;
: add-url-char ( char -- )
  dup bl < if drop exit then
  dup bl 1+ 127 within if web-target add-char else add-code then ;
: add-url { text length -- }
  begin length while
    text length  2dup s" &amp;" starts? if [char] & web-target add-char 5 else
      text c@ add-url-char 1 then
    /string to length to text
  repeat ;

: start-target ( -- ) \ with the server of the address that was split
  web-target clear-field  url-secure? if s" https://" else s" http://" then web-target add-to
  url-host url-host-length web-target add-to ;
: complete-target ( -- ) \ with everything of that address
  start-target
  url-path-length 0= if s" /" else url-path c@ [char] / = if s" " else s" /" then then add-url
  url-path url-path-length add-url ;
: set-target ( text length -- ) trim split-url complete-target ;      \ a full address, where "http://" can be missing

: other-kind? { text length | colon -- flag } \ such as "mailto:"
  text length [char] : first-of to colon
  colon 0>  colon text length [char] / first-of < and  colon text length [char] ? first-of < and ;
: folder-of ( path length -- path length ) \ up to the last /
  begin dup if 2dup last-char [char] / <> else false then while 1- repeat ;
: follow-link { text length | path size -- } \ from the page WEB-BASE
  text length trim [char] # split to length to text 2drop
  text length s" http://" starts?  text length s" https://" starts? or if
    text length set-target exit then
  text length s" //" starts? if \ another server, with encryption if this page has it
    web-base field-text split-url  url-secure? text length 2 /string split-url to url-secure?  complete-target exit then
  text length other-kind? abort" only pages with http or https can be shown"
  web-base field-text split-url  start-target
  text length s" /" starts? if text length add-url exit then
  url-path to path  url-path url-path-length [char] ? first-of to size
  length 0<>  text length s" ?" starts? 0= and if path size folder-of to size drop then
  begin
    text length s" ./" starts? if 2 else
    text length s" ../" starts? if
      path size 1- 0 max folder-of dup 0= if 2drop s" /" then to size to path  3
    else 0 then then
  ?dup while text length rot /string to length to text repeat
  path size add-url  text length add-url ;

\ Whether the way from WEB-BASE to WEB-TARGET gives up encryption. Somebody between the two computers could then read and change everything.
: less-secure? ( -- flag )
  web-base field-text s" https://" starts?  web-target field-text s" https://" starts? 0= and ;

export less-secure? url-secure? url-server
export url-size web-target web-base set-target follow-link split-url starts?
export url-host url-host-length url-path url-path-length
