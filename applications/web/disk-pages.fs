\ Pages on a disk, such as the documentation. Their address is the name of the file, which always has a disk, as in "shared:notes.html".
\ Addresses of web servers begin with "http://" or "https://" here, once SET-TARGET has completed them.

: documentation ( -- text length ) s" doc/index.html" on-system ;
: lessons ( -- text length ) s" learn/index.html" on-system ;
: on-server? ( text length -- flag ) 2dup s" http://" starts? >r s" https://" starts? r> or ;
: on-disk? ( text length -- flag ) dup if on-server? 0= else 2drop false then ;
: system-page? ( text length -- flag ) 2dup on-disk? if on-system? else 2drop false then ;
\ Whether a typed address is a file. A computer can have a colon as well, but then a number follows.
: ends? { text length end size -- flag }
  length size < if false exit then  text length + size - size end size text= ;
: page-name? ( name length -- flag ) 2dup s" .html" ends? >r s" .htm" ends? r> or ;
: file-typed? { text length | colon -- flag }
  text length on-server? if false exit then
  text length [char] : first-of to colon
  colon 0>  colon 1+ length < and  colon text length [char] / first-of < and if
    text colon 1+ + c@ [char] 0 - 10 u< 0= exit
  then
  text length page-name? if text length file-exists? else false then ;

\ ---- The place in an address

: hex-digits? { text length -- flag }
  length 2 > if text 1+ c@ digit-value 16 <  text 2 + c@ digit-value 16 <  and else false then ;
: url-character { text length -- char size } \ "%3A" stands for a colon
  text c@ [char] % =  text length hex-digits? and if
    text 1+ c@ digit-value 16 *  text 2 + c@ digit-value +  3
  else text c@ 1 then ;
\ Without the place, which WANTED-PLACE gets
: take-place { text length | at size -- text length }
  0 wanted-place c!
  text length [char] # first-of  dup 1+ to at
  begin at length <  wanted-place c@ place-size < and while
    text at + length at - url-character to size  wanted-place append-char  size +to at
  repeat text swap ;

\ ---- From one file to the other

: add-path { text length | size -- } \ to WEB-TARGET
  begin length while
    text length s" &amp;" starts? if [char] & 5 else text length url-character then to size
    dup bl < if drop else web-target add-char then
    text length size /string to length to text
  repeat ;
: up-one ( path length -- path length ) dup if 1- folder-of then ;
: follow-path { text length | disk disk-length path size -- } \ from WEB-BASE
  web-base field-text to size to path
  path size [char] : first-of 1+ size min to disk-length  path to disk
  path size disk-length /string folder-of to size to path
  text length s" /" starts? if 0 to size  text length 1 /string to length to text then
  begin
    text length s" ./" starts? if 2 else
    text length s" ../" starts? if path size up-one to size to path  3 else 0 then then
  ?dup while text length rot /string to length to text repeat
  web-target clear-field  disk disk-length web-target add-to  path size web-target add-to  text length add-path ;
: complete-folder ( -- ) \ "doc/" stands for the first page there
  web-target field-text folder-name? if s" index.html" web-target add-to then ;

\ ---- What the rest of the program uses. Both set WEB-TARGET and WANTED-PLACE.

: set-address ( text length -- ) \ as it is typed
  trim  2dup s" file:" starts? if 5 /string true else 2dup file-typed? then if
    take-place web-target clear-field web-target add-to  complete-folder exit
  then
  2dup take-place 2drop set-target ;
: follow-address ( text length -- ) \ a link of the page WEB-BASE
  web-base field-text on-disk? 0= if 2dup follow-link take-place 2drop exit then
  trim  2dup on-server? if 2dup take-place 2drop set-target exit then
  take-place  dup 0= if 2drop web-base field-text web-target set-field exit then
  2dup other-kind? abort" only pages with http or https and pages of the same disk can be shown"
  follow-path complete-folder ;

\ The file in the memory that is otherwise for the answer of a server
: room-for-raw { bytes | count new -- }
  bytes 4096 / 2 + to count
  count pages to new  new 0= abort" there is not enough memory"
  raw if raw raw-room 4096 / 1+ free-pages then
  new to raw  count 1- 4096 * to raw-room ;
: read-target ( -- ) \ WEB-TARGET
  web-target field-text read-file { text length }
  ['] room-for-raw length swap catch ?dup if text length free-file throw then
  text raw length move  text length free-file
  length to raw-length  raw to raw-body  false to raw-cut  raw length + answer-end erase ;
