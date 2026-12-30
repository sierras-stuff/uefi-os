\ The tree of wordlists: making lists, and moving words between them.
\
\ dictionary.c defines and finds words, as it has to do that for this file as well. The
\ words below that others do not need go to the first list that this file makes.

\ The parts of a wordlist and of a word. See struct wordlist and struct word in internal.h.
\ Both begin with a link to a word, so a chain can be followed from the list to its end.

  8 offset: list-here
 16 offset: list-end
 40 offset: list-start
 48 offset: list-parent
 56 offset: list-child                   \ the first one
 64 offset: list-sibling                 \ the next one with the same parent
 72 offset: list-name                    \ the word that enters it
 80 offset: list-freed                   \ a bit for each page that is not ours now
120 constant list-header
256 constant list-pages                  \ memory for each list, with the header

  8 offset: >code
 16 offset: >does                        \ what is after DOES>, or the length of the body
 36 offset: >flags
: word-start ( word -- address ) 24 + @ ;                \ its name comes first
: word-name  ( word -- text length ) dup word-start swap 32 + l@ ;
: word-flags ( word -- flags ) >flags l@ ;
4 constant hidden-flag                   \ still being defined
: wordlist-name? ( word -- flag ) >code @ [kernel'] run_wordlist = ;

current-wordlist constant root-list
: in-branch? ( list branch -- flag ) \ whether a list is the branch or inside of it
  begin over while
    2dup = if 2drop true exit then  swap list-parent @ swap
  repeat 2drop false ;

: check-no-definition ( -- )
  defining @ abort" already in a definition; end it with ;" ;
: check-not-root ( -- )
  current-wordlist root-list = abort" this is the outermost wordlist" ;

\ Looking through all words

: link-to ( word list -- address | 0 ) \ of the link in the list that leads to the word
  begin 2dup @ <> while @ dup 0= if nip exit then repeat nip ;
: word-exists? ( xt -- flag )
  dup 0= if exit then
  0 begin next-wordlist dup while 2dup link-to if 2drop true exit then repeat 2drop false ;
: find-in { text length list -- word | 0 }
  begin list @ to list  list while
    text length list word-name text=  list word-flags hidden-flag and 0= and
    if list exit then
  repeat 0 ;

\ Making lists. FORGET.FS has WORDLIST, which first looks for memory to free.

: unlink-word ( word -- ) \ takes it out of its list
  0 begin next-wordlist dup while
    2dup link-to ?dup if nip over @ swap ! drop exit then
  repeat 2drop ;
: new-wordlist ( "name" -- )
  undisturbed check-no-definition
  [kernel'] run_wordlist (create) 0 ,
  list-pages pages dup 0= if
    newest unlink-word true abort" there is not enough memory for another wordlist" then
  { list }
  list list-header erase
  list list-header +  dup list list-start !  list list-here !
  list list-pages 4096 * +  list list-end !
  current-wordlist list list-parent !
  current-wordlist list-child @ list list-sibling !  list current-wordlist list-child !
  newest list list-name !  list newest >body !
  list enter-wordlist ;
: end-wordlist ( -- ) check-not-root  current-wordlist list-parent @ enter-wordlist ;

\ Moving words. They stay in the memory of the list where they were defined.

: move-word ( word list -- )
  undisturbed  over unlink-word  2dup @ swap !  !  1 definition-changes +! ;
: next-name ( text length -- rest length name length )
  begin dup if over c@ bl <= else false then while 1 /string repeat
  2dup begin dup if over c@ bl > else false then while 1 /string repeat
  2swap 2 pick - ;
: move-words ( list "names" -- ) \ those on the rest of the line
  { list | name length }
  check-no-definition  current-wordlist claim-wordlist  list claim-wordlist
  10 parse begin next-name dup while
    to length to name
    name length current-wordlist find-in ?dup 0= if
      name length s" is not in this wordlist" error-about then
    list move-word
  repeat 2drop 2drop ;
: export ( "names" -- ) check-not-root  current-wordlist list-parent @ move-words ;
: public ( "names" -- ) check-not-root  root-list move-words ;

\ The first list. It gets what is above, except for the words that are for everyone.
new-wordlist system-words
current-wordlist  dup constant system-list  forth
dup move-words (set-flag) (parse) (parse-name) (create)
dup move-words (task-part:) (stack-base) (source-text) (source-length)
dup move-words (error-place-variable) (locals-names) (free-pages) (pages-in-use?)
dup move-words list-here list-end list-start list-parent list-child list-sibling list-name
dup move-words list-freed list-header list-pages >code >does >flags word-start hidden-flag
dup move-words root-list in-branch? check-no-definition check-not-root link-to find-in
dup move-words wordlist-name? unlink-word new-wordlist move-word
move-words move-words
system-words
