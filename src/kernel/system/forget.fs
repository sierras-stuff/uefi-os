\ FORGET: removes a wordlist, but keeps the words that are still in use.
\
\ No name of a forgotten list can be found any more, so nothing new can use its words. What
\ was defined before may still call them, though. So, as in garbage collection, this searches for
\ addresses, starting with everything that is certainly in use: the wordlists that are left, and the
\ stacks of all tasks. A forgotten word whose address turns up is in use, and what it contains is
\ searched as well. The memory of all others is freed, in whole pages.
\
\ Nothing tells whether a number is an address. If it could be one, it counts, so sometimes
\ a word is kept without need, but none is freed that is in use. Only memory from PAGES is not
\ searched, since its owner is unknown.
\
\ This list is searched, too. So no VALUE or VARIABLE here may have the address of a word
\ during the search. The stacks may, because the search leaves out what this puts there.

\ In the flags of a word. Above them is the size of a forgotten word, with name and data.
16 constant in-use-flag
32 constant searched-flag
 8 constant size-shift
: word-size  ( word -- n ) word-flags size-shift rshift ;
: set-flags  ( flags word -- ) >flags dup l@ rot or swap l! ;
: code-word? ( word -- flag ) word-kind 1 = ;            \ made with CODE by a user

: first-forgotten ( -- list | 0 ) root-list list-sibling @ ;
: in-list? ( address list -- flag ) dup list-end @ within ;

\ ---- Finding out what is in use

0 value lowest  0 value highest          \ the range that has all forgotten lists
false value found                        \ a word that has yet to be searched

: find-range ( -- )
  first-forgotten to lowest  0 to highest
  first-forgotten begin dup while
    dup lowest min to lowest  dup list-end @ highest max to highest  list-sibling @
  repeat drop ;

: use-word ( word -- )
  dup word-flags in-use-flag and if drop exit then
  in-use-flag swap set-flags  true to found ;

: word-around { address list | word -- word | 0 } \ the word that has the address in it
  list @ to word
  begin word while
    address word word-start - word word-size u< if word exit then
    word @ to word
  repeat 0 ;
\ An address is that of a word if it is anywhere in it. If it has to be exact, only that of
\ the word itself or of its body counts.
: check-address ( address exact? -- )
  over lowest highest within 0= if 2drop exit then
  { address exact? | list word }
  first-forgotten to list
  begin list while
    address list in-list? if
      address list word-around to word
      word 0= if exit then
      exact? if address word = address word >body = or 0= if exit then then
      word use-word exit
    then list list-sibling @ to list
  repeat ;

: in-code? ( address word -- flag ) \ or in the two bytes that END-CODE adds
  dup >body @ swap >does @ 2 + bounds swap within ;
: check-code-address ( address -- )
  dup code-area - code-area-size u< 0= if drop exit then
  { address | list word }
  first-forgotten to list
  begin list while
    list to word
    begin word @ to word  word while
      word code-word? if address word in-code? if word use-word then then
    repeat list list-sibling @ to list
  repeat ;

\ Searches data. An address may be at any place, for example after a byte. But the end of one
\ number and the start of the next can easily look like an address, too. So at odd places
\ it has to be exact.
: search-for-words ( address end -- )
  begin lowest highest next-pointer 2dup u< while
    over @ 2 pick 7 and 0<> check-address  swap 1+ swap
  repeat 2drop ;
: search-for-code ( address end -- )
  begin code-area dup code-area-size + next-pointer 2dup u< while
    over @ check-code-address  swap 1+ swap
  repeat 2drop ;
: search ( address end -- ) 2dup search-for-words search-for-code ;

\ Machine code can also have addresses in 32 bits, and distances. The CPU counts those from
\ the end of the instruction, which can have a number of 1, 2 or 4 bytes after the distance.
: check-both ( address -- ) dup false check-address check-code-address ;
: signed-l@ ( address -- n ) l@ dup $80000000 and if $100000000 - then ;
\ A distance comes after CALL or JMP, after the two bytes of a conditional jump, or after the
\ byte that says what the operands are, if that has the value for a distance. Without this
\ check, too many other bytes would look like one.
: distance-at? { place start | before -- flag }
  place start u> 0= if false exit then
  place 1- c@ to before
  before $fe and $e8 =  before $c7 and $05 = or if true exit then
  before $f0 and $80 = 0= if false exit then
  place 1- start u> if place 2 - c@ $0f = else false then ;
: search-distance ( address -- )
  dup signed-l@ + 4 +
  dup check-both  dup 1+ check-both  dup 2 + check-both  4 + check-both ;
: search-code ( word -- )
  dup code-word? 0= if drop exit then
  dup >body @ swap >does @ over + over { place end start }
  begin place 4 + end u> 0= while
    place 8 + end u> 0= if place @ check-both then
    place l@ false check-address
    place start distance-at? if place search-distance then  1 +to place
  repeat ;

\ What one task uses. Returns false if that is unknown.
\
\ The return stack has the definitions that have yet to go on, and the texts that are being
\ interpreted. The kernel stack is full of old addresses that mean nothing, so the search there is
\ only for machine code to return to.
: search-kernel-stack { task address -- known? }
  \ Machine code of the user may have moved to a stack of its own.
  address task task-kernel-guard @ task task-kernel-top @ within 0= if false exit then
  address task task-kernel-top @ search-for-code true ;
: search-stacks { task sp rp -- }
  rp task task-return-base @ search  sp task task-stack-base @ search ;
: search-state ( task -- )
  dup task-source @ false check-address
  dup task-error-place @ false check-address
  task-word @ false check-address ;

0 value sp-before  0 value rp-before     \ of this task, before this puts something there
: search-this-task ( -- known? )
  this-task kernel-sp search-kernel-stack 0= if false exit then
  this-task sp-before rp-before search-stacks  this-task search-state true ;
: search-task { task -- known? }
  task task task-kernel-sp @ search-kernel-stack 0= if false exit then
  task task task-sp @ task task-rp @ search-stacks
  task task-ip @ false check-address  task search-state true ;
: search-tasks ( -- known? )
  search-this-task 0= if false exit then
  this-task begin task-next @ dup this-task <> while
    dup search-task 0= if drop false exit then
  repeat drop true ;

\ Another processor may run a word. Its stacks can have addresses, too. Until its results are taken,
\ the word and the results count.
: search-processor { n | word -- }
  n processor-work to word  word 0= if 2drop exit then
  word false check-address search
  n processor-working? if 3 0 do n i processor-stack search loop then ;
: search-processors ( -- ) processor-total 1 ?do i search-processor loop ;

\ The blocks of tables (common/language/tables.fs). Those of a forgotten table only count once that is in use.
: search-block ( block -- ) dup block-header +  over block-pages @ 4096 * rot + search ;
: forgotten? ( word -- flag ) \ whether it is in a forgotten list
  first-forgotten begin dup while  2dup in-list? if 2drop true exit then  list-sibling @ repeat nip ;
: search-blocks ( -- )
  all-blocks @ begin dup while
    dup block-table @ forgotten? 0= if dup search-block then  block-link @
  repeat drop ;
: search-blocks-of { table -- }
  all-blocks @ begin dup while
    dup block-table @ table = if dup search-block then  block-link @
  repeat drop ;
: free-blocks-of { table | link -- }
  all-blocks to link
  begin link @ while
    link @ block-table @ table = if
      link @ dup block-link @ link !  dup block-pages @ free-pages
    else link @ block-link to link then
  repeat ;

: search-lists ( -- ) \ those that are left
  0 begin next-wordlist dup while
    dup root-list in-branch? if
      dup list-start @ over list-here @ search
      dup begin @ dup while dup search-code repeat drop
    then
  repeat drop ;
: search-word { word -- } \ without the link to another word, which is not a use
  searched-flag word set-flags
  word >does @ false check-address
  word >body  word word-start word word-size +  search  word search-code  word search-blocks-of ;
: search-found ( -- )
  begin found while
    false to found
    first-forgotten begin dup while
      dup begin @ dup while
        dup word-flags in-use-flag searched-flag or and in-use-flag =
        if dup search-word then
      repeat drop list-sibling @
    repeat drop
  repeat ;

\ ---- Freeing the rest

: drop-unused ( list -- )
  begin dup @ ?dup while                 \ link word
    dup word-flags in-use-flag and if
      dup >flags dup l@ in-use-flag searched-flag or invert and swap l!  nip
    else dup free-blocks-of  @ over ! then
  repeat drop ;

create pages-used list-pages allot       \ whether something is in use on each
: mark-pages { list | word -- }
  pages-used list-pages erase
  list @ 0<> pages-used c!               \ the first page has the list itself
  list to word
  begin word @ to word  word while
    word word-start word word-size + 1- list - 4096 / 1+
    word word-start list - 4096 / ?do true pages-used i + c! loop
  repeat ;
: freed-bit ( page list -- mask address ) \ whether it was freed before
  list-freed over 64 / cells +  1 rot 63 and lshift swap ;
: free-page { page list | address mask -- }
  pages-used page + c@ if exit then
  page list freed-bit to address to mask
  address @ mask and if exit then
  mask address +!                        \ the bit was 0
  page 4096 * list + 1 free-pages ;
\ The first page goes last, because it says which ones are free already.
: free-unused-pages ( list -- )
  dup mark-pages  0 list-pages 1- do i over free-page -1 +loop drop ;

: sweep ( -- )
  root-list list-sibling { link | list }
  begin link @ to list  list while
    list drop-unused  list free-code-pages
    list @ if list list-sibling to link else
      list list-sibling @ link ! then    \ nothing is left of it
    list free-unused-pages
  repeat ;
: free-forgotten ( -- )
  undisturbed  sp@ to sp-before  rp@ to rp-before
  find-range  highest 0= if exit then
  bring-tasks-home 0= if exit then       \ as their stacks change elsewhere. They cannot leave again during this.
  true to found                          \ there may be some from a search that failed
  search-tasks 0= if exit then           \ keep everything for now
  search-processors search-lists search-blocks search-found sweep ;

\ ---- Taking a branch out of the tree. Its lists become siblings of the outermost one.

: home ( word -- list | 0 ) \ the list in whose memory a word is, if not FORTH
  0 begin next-wordlist dup while
    dup forth-list <> if 2dup in-list? if nip exit then then
  repeat nip ;
\ Puts the words of a branch back in the lists whose memory they are in, from the last to
\ the first. EXPORT may have put them anywhere.
variable gathered  0 gathered !
: gather-from { branch link | word -- }
  begin link @ to word  word while
    word home dup if branch in-branch? then if
      word @ link !  gathered @ word !  word gathered !
    else word to link then
  repeat ;
: put-back ( word -- )
  dup home { word link }
  begin word link @ u< while link @ to link repeat
  link @ word !  word link ! ;
: gather-words ( branch -- )
  0 begin next-wordlist dup while 2dup gather-from repeat 2drop
  begin gathered @ ?dup while dup @ gathered !  put-back repeat ;

: set-sizes ( list -- ) \ each word goes on to the name of the next
  dup list-here @ { word end }
  begin word @ to word  word while
    end word word-start - size-shift lshift word set-flags  word word-start to end
  repeat ;
: detach { list | child -- }
  list list-child @ to child
  begin child while child list-sibling @  child recurse  to child repeat
  list set-sizes
  list drop-wordlist  list drop-part     \ It is no longer available, or a part.
  0 list list-name @ >body !             \ definitions may still have this word
  0 list list-name !  0 list list-parent !  0 list list-child !
  first-forgotten list list-sibling !  list root-list list-sibling ! ;
: unlink-list ( list -- )
  dup list-parent @ list-child begin 2dup @ <> while @ list-sibling repeat
  swap list-sibling @ swap ! ;

\ ---- The command

\ What this file is in, and what interrupts run. C has the address of the latter.
kernel' interrupt_word @ home constant interrupt-list
: needed? ( branch -- flag )
  system-list over in-branch?  interrupt-list rot in-branch? or ;
: refuse ( word text length -- ) rot word-name 2swap error-about ;
: check-forgettable { word | branch other -- }
  word wordlist-name? 0= if word s" is not a wordlist" refuse then
  word >body @ to branch
  branch needed? if word s" is needed by the system" refuse then
  current-wordlist branch in-branch? if word s" is in use; leave it first" refuse then
  this-task to other
  begin other task-next @ to other  other this-task <> while
    other task-list @ branch in-branch? if word s" is in use by another task" refuse then
  repeat ;
: others-define? ( -- flag )
  this-task begin task-next @ dup this-task <> while
    dup task-defining @ if drop true exit then
  repeat drop false ;

0 value before-freeing                  \ a word that removes what a part of the system notes about forgotten words, or 0

\ Taking words out of lists could change the one before an unfinished one.
: try-forget ( "name" -- done? )
  undisturbed others-define?  bring-tasks-home 0= or if false exit then
  ' dup check-forgettable
  dup unlink-word  0 over !              \ it still is in memory that is searched
  >body @  dup gather-words  dup unlink-list  detach
  before-freeing ?dup if execute then
  free-forgotten  1 definition-changes +!  true ;
: forget ( "name" -- )
  check-no-definition
  begin try-forget 0= while
    this-task task-alone @ abort" another task is defining a word or is busy in machine code"
    wait-turn
  repeat ;

\ Some words may have become unused since the last time.
: wordlist ( "name" -- ) free-forgotten new-wordlist ;

root-list move-words forget wordlist
