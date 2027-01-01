\ The choices for a question are one text, with a | between them.

: choice-count ( choices length -- n ) [char] | count-char 1+ ;
: nth-choice ( choices length n -- text length ) \ from 0
  0 ?do [char] | scan 1 /string loop
  2dup [char] | scan nip - ;
