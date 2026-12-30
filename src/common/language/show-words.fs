\ WORDS and WORDLISTS, which show what there is. They are ALONE, because another task could
\ change the lists.

: .word ( word -- ) word-name type ;
: internal? ( word -- flag ) \ such as (loop), but not the comment
  dup word-name 1 > swap c@ [char] ( = and  swap word-flags hidden-flag and or ;
: list-words ( list -- )
  begin @ dup while dup internal? 0= if dup .word space then repeat drop ;
: .list { list -- } \ the names that lead to it, such as NET-WORDS INTERNALS
  list forth-list in-branch?  list forth-list <> and if
    list list-parent @ forth-list <> if list list-parent @ recurse space then
  then
  list list-name @ .word ;
: words ( -- ) \ those that are available, the nearest first
  alone 0 begin dup available ?dup while
    cr  dup .list ." : " list-words  1+
  repeat drop ;

: available? { list | n -- flag }
  begin n available dup while list = if true exit then  1 +to n repeat ;
: count-words { list | n -- n } begin list @ to list  list while 1 +to n repeat n ;
: list-depth { list | n -- n } begin list list-parent @ to list  list while 1 +to n repeat n ;
: show-list { list -- }
  list list-depth 2* spaces  list list-name @ .word ." : "
  list count-words 0 .r ."  words, "
  list list-here @ list list-start @ - 1023 + 1024 / 0 .r ."  KiB"
  list current-wordlist = if ."  (current)" else
    list available? if ."  (available)" then then ;
: wordlists ( -- ) \ the whole tree
  alone 0 begin next-wordlist dup while
    cr  dup root-list in-branch? if dup show-list else
      ." forgotten, but still in use: "
      dup begin @ dup while dup .word space repeat drop
    then
  repeat drop cr ;

root-list move-words words wordlists
