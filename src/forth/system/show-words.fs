\ WORDS and WORDLISTS, which show what there is. They are ALONE, because another task could
\ change the lists.

: .word ( word -- ) word-name type ;
: internal? ( word -- flag ) \ such as (loop), but not the comment
  dup word-name 1 > swap c@ [char] ( = and  swap word-flags hidden-flag and or ;
: list-words ( list -- )
  begin @ dup while dup internal? 0= if dup .word space then repeat drop ;
: words ( -- ) \ those that can be used now, the nearest first
  alone current-wordlist begin dup while
    cr  current-wordlist root-list <> if dup list-name @ .word ." : " then
    dup list-words  list-parent @
  repeat drop ;

: count-words ( list -- n ) 0 swap begin @ dup while swap 1+ swap repeat drop ;
: list-depth ( list -- n ) 0 swap begin list-parent @ dup while swap 1+ swap repeat drop ;
: show-list ( list -- )
  dup list-depth 2* spaces  dup list-name @ .word ." : "
  dup count-words 0 .r ."  words, "
  dup list-here @ over list-start @ - 1023 + 1024 / 0 .r ."  KiB"
  current-wordlist = if ."  (current)" then ;
: wordlists ( -- ) \ the whole tree
  alone 0 begin next-wordlist dup while
    cr  dup root-list in-branch? if dup show-list else
      ." forgotten, but still in use: "
      dup begin @ dup while dup .word space repeat drop
    then
  repeat drop cr ;

public words wordlists
