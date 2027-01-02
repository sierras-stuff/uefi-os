\ Wordlists: making lists, moving words between them, and which are available at first.
\
\ dictionary.c defines and finds words, as it has to do that for this file as well.
\ wordlists.c has the search order. This file ends with the first list that it makes, and moves
\ there what programs do not need.

\ The parts of a wordlist and of a word. See struct wordlist and struct word in internal.h.
\ Both begin with a link to a word, so a chain can be followed from the list to its end.

  8 offset: list-here
 16 offset: list-end
 40 offset: list-start
 48 offset: list-parent
 56 offset: list-child                   \ the first one
 64 offset: list-sibling                 \ the next one with the same parent
 72 offset: list-name                    \ the word that enters it
 80 offset: list-freed                   \ a bit for each page that is freed now
128 constant list-header
256 constant list-pages                  \ memory for each list, with the header

  8 offset: >code
 16 offset: >does                        \ what is after DOES>, or the length of the body
 36 offset: >flags
: word-start ( word -- address ) 24 + @ ;                \ its name comes first
: word-name  ( word -- text length ) dup word-start swap 32 + l@ ;
: word-flags ( word -- flags ) >flags l@ ;
4 constant hidden-flag                   \ still being defined
: wordlist-name? ( word -- flag ) >code @ [kernel'] run_wordlist = ;

current-wordlist constant forth-list
forth-list list-parent @ constant root-list              \ ONLY
: in-branch? ( list branch -- flag ) \ whether a list is the branch or inside of it
  begin over while
    2dup = if 2drop true exit then  swap list-parent @ swap
  repeat 2drop false ;

: check-no-definition ( -- )
  defining @ abort" already in a definition; end it with ;" ;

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
: make-wordlist ( name length -- )
  undisturbed check-no-definition
  [kernel'] run_wordlist create-word drop  0 ,  first-only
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
: new-wordlist ( "name" -- ) parse-name make-wordlist ;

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
: export ( "names" -- )
  current-wordlist list-parent @ dup 0= abort" this is the outermost wordlist" move-words ;

\ A part of the system is a list in FORTH. It has the words for everyone, and a list called
\ INTERNALS with all others. PART makes both, and what follows goes into the inner one until
\ EXPORT moves it. DEFAULT-WORDS makes all parts available, but not what is internal.

32 8 table: >part                        \ n -- address
0 value part-count
: add-part ( list -- ) part-count ['] >part need-entry !  1 +to part-count ;
: drop-part { list | kept -- } \ if it is one
  0 to kept
  part-count 0 ?do
    i >part @  0 i >part !               \ so that FORGET can free its words
    dup list = if drop else kept >part !  1 +to kept then
  loop
  kept to part-count ;
: part ( "name" -- )
  forth-list enter-wordlist  new-wordlist  current-wordlist add-part
  s" internals" make-wordlist ;
: default-words ( -- )
  root-list enter-wordlist
  part-count 0 ?do i >part @ enter-wordlist loop
  forth-list enter-wordlist ;

\ The first part. It gets what is above, except for the words that are for everyone.
part system-words
current-wordlist constant system-list
forth
system-list move-words (set-flag) (parse) (parse-name) (create) create-word
system-list move-words (task-part:) (stack-base) (source-text) (source-length)
system-list move-words (error-place-variable) (locals-names) (free-pages) (pages-in-use?)
system-list move-words list-here list-end list-start list-parent list-child list-sibling list-name
system-list move-words list-freed list-header list-pages >code >does >flags word-start hidden-flag
system-list move-words forth-list root-list in-branch? check-no-definition link-to find-in
system-list move-words wordlist-name? unlink-word make-wordlist new-wordlist move-word
system-list move-words part-count >part add-part drop-part
system-list move-words blocks-per-table table-size table-first table-room table-private table-blocks table-header memory-pages memory-mode
system-list move-words block-link block-pages block-table block-private block-header all-blocks grow-table user-mode
system-list list-parent @ move-words part next-name
root-list move-words end-wordlist export default-words
system-list move-words move-words
system-words internals
