\ The command DOWNLOAD saves a file from a web server. It has no window.

default-words file-words internals ui-words internals
part download-words

65536 1024 * constant most-download      \ 64 MiB. All of it is in memory before the file is written.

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
: save-target ( -- )
  most-download to most-answer  true to any-kind?
  fetch-all check-answer whole-body { text length }
  text length download-name count -1 write-over      \ An existing file stays as it is.
  ." saved " download-name count type ." , " length . ." bytes" cr ;

: run-download ( address length name length -- )
  { address length name size }
  length 0= abort" an address is missing"
  address length set-target  web-target field-text name size name-for-file  cr save-target ;

export run-download
