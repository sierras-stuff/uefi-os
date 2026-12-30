\ Messages: writing down their parts, one after the other.
\
\ Networks send the highest byte of a number first, unlike the CPU, so NET-W@ and similar words take
\ the place of W@. PUT-AT says where a message begins. Each PUT- word then adds one item behind the
\ last one, so a definition with them reads like the description of the message:
\
\   kind put-w  our-mac put-mac  our-address put-l
\
\ There is only one place for all tasks, so these are for words that begin with ALONE.

6 constant mac-bytes
: move-mac ( from to -- ) mac-bytes move ;

0 value put-place                        \ of the next item
: put-at    ( address -- ) to put-place ;
: put-c     ( n -- ) put-place c!  1 +to put-place ;
: put-w     ( n -- ) put-place net-w!  2 +to put-place ;
: put-l     ( n -- ) put-place net-l!  4 +to put-place ;
: put-bytes ( address length -- ) tuck put-place swap move  +to put-place ;
: put-mac   ( address -- ) mac-bytes put-bytes ;
: put-zeros ( n -- ) put-place over erase  +to put-place ;
: put-length ( start -- length ) put-place swap - ;      \ of what we have put since then
