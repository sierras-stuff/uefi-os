\ Saving a file from a web server. What arrives is from outside, so a process handles it. It gets the
\ addresses and the name as copies of the variables here.

65536 1024 * constant most-download      \ 64 MiB. All of it is in memory before the file is written.
create download-name max-path 1+ allot

: body ( -- text length ) raw-body raw raw-length + over - ;
\ A connection can end too early, and then only this length tells that something is missing.
: whole-body ( -- text length )
  body  s" content-length" head-line dup 0= if 2drop exit then
  whole-number 0= wrong-answer  { text length wanted }
  length wanted < abort" the connection has ended before all of the file was there"  text wanted 0 max ;
: check-answer ( -- )
  web-code 200 <> if s" The server reports problem " type web-code 0 .r cr then
  web-code 200 <> abort" the server did not send the file"
  s" transfer-encoding" head-line nip abort" the server sent the file in a form that is not supported" ;
: fetch-all ( -- ) \ also from another address, if the server says so
  0 to moves  begin-fetch
  begin
    begin fetch-step fetch-nothing <> while go-on repeat
    raw-cut abort" that file is larger than 64 MiB"
    read-head
  moved? while follow-move repeat ;
: run-download ( -- ) \ in the process
  0 to raw  fetch-nothing to fetch-step  0 to connection
  262144 to answer-room  most-download to most-answer  true to any-kind?
  fetch-all check-answer whole-body { text length }
  text length download-name count -1 write-over      \ An existing file stays as it is.
  ." saved " download-name count type ." , " length . ." bytes" cr ;

\ ---- The command

: name-in-target ( -- name length ) \ the last part of the address
  web-target field-text split-url
  url-path  url-path url-path-length [char] ? first-of  without-folder ;
: choose-name { name length -- } \ which can also be only a folder, or empty
  name length folder-name? if
    name-in-target dup 0= abort" the address does not end with a name; add one, as in download example.com/ page"
    name length in-folder 2swap 2drop to length to name
  then
  name length check-name check-writable  2dup file-exists? abort" that file exists already"
  download-name place-text ;
\ Unlike IN-PROCESS, this lets other tasks go on, such as the one that draws the desktop.
: wait-for-download { helper -- }
  0 0 ['] run-download helper start-in-process  helper wait-for-process  helper finish-process ;
: download-apart ( -- )
  process { helper }  helper ['] wait-for-download catch  dup if nip then  helper end-process  throw ;
: download ( "address" "name" -- )
  parse-name file-name { address length name size }
  length 0= abort" an address is missing"
  address length set-target  name size choose-name  cr download-apart ;

export download
