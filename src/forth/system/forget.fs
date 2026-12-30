\ FORGET: removes a wordlist, but keeps the words that are still in use.
\
\ No name of a forgotten list can be found any more, so nothing new can use its words. What
\ was defined before may still call them, though. So, as in garbage collection, we search for
\ addresses, starting with everything that is certainly in use: the wordlists that are left,
\ and the stacks of all tasks. A forgotten word whose address turns up is in use, and what it
\ contains is searched as well. The memory of all others is freed, in whole pages.
\
\ Nothing tells whether a number is an address. If it could be one, it counts, so sometimes
\ a word is kept without need, but none is freed that is in use. Only memory from PAGES is not
\ searched, since we do not know who has it.
\
\ This list is searched, too. So no VALUE or VARIABLE here may have the address of a word
\ during the search. The stacks may, because the search leaves out what we put there.

\ In the flags of a word. Above them is the size of a forgotten word, with name and data.
16 constant in-use-flag
32 constant searched-flag
 8 constant size-shift
: word-size  ( word -- n ) word-flags size-shift rshift ;
: set-flags  ( flags word -- ) >flags dup l@ rot or swap l! ;
: code-word? ( word -- flag ) word-kind 1 = ;            \ made with CODE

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

: word-around ( address list -- word | 0 ) \ the word that has the address in it
  begin @ dup while
    2dup word-start - over word-size u< if nip exit then
  repeat nip ;
\ An address is that of a word if it is anywhere in it. If it has to be exact, only that of
\ the word itself or of its body counts.
: check-address ( address exact? -- )
  over lowest highest within 0= if 2drop exit then
  first-forgotten begin dup while        \ address exact? list
    2 pick over in-list? if
      2 pick swap word-around            \ address exact? word
      dup 0= if 2drop drop exit then
      swap if 2dup =  2 pick 2 pick >body = or  0= if 2drop exit then then
      use-word drop exit
    then list-sibling @
  repeat 2drop drop ;

: in-code? ( address word -- flag ) \ or in the two bytes that END-CODE adds
  dup >body @ swap >does @ 2 + bounds swap within ;
: check-code-address ( address -- )
  dup code-area - code-area-size u< 0= if drop exit then
  first-forgotten begin dup while        \ address list
    dup begin @ dup while                \ address list word
      dup code-word? if 2 pick over in-code? if dup use-word then then
    repeat drop list-sibling @
  repeat 2drop ;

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
: search-distance ( address -- )
  dup signed-l@ + 4 +
  dup check-both  dup 1+ check-both  dup 2 + check-both  4 + check-both ;
: search-code ( word -- )
  dup code-word? 0= if drop exit then
  dup >body @ swap >does @ over +        \ address end
  begin over 4 + over u> 0= while
    over 8 + over u> 0= if over @ check-both then
    over l@ false check-address  over search-distance  swap 1+ swap
  repeat 2drop ;

\ What one task uses. Returns false if we do not know.
\
\ The return stack has the definitions that have yet to go on, and the texts that are being
\ interpreted. The kernel stack is full of old addresses that mean nothing, so there we only
\ look for machine code to return to.
: search-kernel-stack ( task address -- known? )
  \ Machine code of the user may have moved to a stack of its own.
  2dup swap dup task-kernel-guard @ swap task-kernel-top @ within
  0= if 2drop false exit then
  swap task-kernel-top @ search-for-code true ;
: search-stacks ( task sp rp -- )
  2 pick task-return-base @ search  swap task-stack-base @ search ;
: search-state ( task -- )
  dup task-source @ false check-address
  dup task-error-place @ false check-address
  task-word @ false check-address ;

0 value sp-before  0 value rp-before     \ of this task, before we put something there
: search-this-task ( -- known? )
  this-task kernel-sp search-kernel-stack 0= if false exit then
  this-task sp-before rp-before search-stacks  this-task search-state true ;
: search-task ( task -- known? )
  dup dup task-kernel-sp @ search-kernel-stack 0= if drop false exit then
  dup dup task-sp @ over task-rp @ search-stacks
  dup task-ip @ false check-address  search-state true ;
: search-tasks ( -- known? )
  search-this-task 0= if false exit then
  this-task begin task-next @ dup this-task <> while
    dup search-task 0= if drop false exit then
  repeat drop true ;

: search-lists ( -- ) \ those that are left
  0 begin next-wordlist dup while
    dup root-list in-branch? if
      dup list-start @ over list-here @ search
      dup begin @ dup while dup search-code repeat drop
    then
  repeat drop ;
: search-word ( word -- ) \ without the link to another word, which is not a use
  searched-flag over set-flags
  dup >does @ false check-address
  dup >body over word-start 2 pick word-size + search  search-code ;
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
    else @ over ! then
  repeat drop ;

create pages-used list-pages allot       \ whether something is in use on each
: mark-pages ( list -- )
  pages-used list-pages erase
  dup @ 0<> pages-used c!                \ the first page has the list itself
  dup begin @ dup while                  \ list word
    2dup word-start swap - 4096 /        \ first page
    over word-start 2 pick word-size + 1- 3 pick - 4096 /
    1+ swap ?do true pages-used i + c! loop
  repeat 2drop ;
: freed-bit ( page list -- mask address ) \ whether we have freed it before
  list-freed over 64 / cells +  1 rot 63 and lshift swap ;
: free-page ( page list -- )
  over pages-used + c@ if 2drop exit then
  2dup freed-bit 2dup @ and if 2drop 2drop exit then
  dup @ rot or swap !
  swap 4096 * + 1 free-pages ;
\ The first page goes last, because it says which ones are free already.
: free-unused-pages ( list -- )
  dup mark-pages  0 list-pages 1- do i over free-page -1 +loop drop ;

: sweep ( -- )
  root-list list-sibling begin dup @ ?dup while          \ link list
    dup drop-unused  dup free-code-blocks
    dup @ if nip dup list-sibling swap else
      2dup list-sibling @ swap ! then    \ nothing is left of it
    free-unused-pages
  repeat drop ;
: free-forgotten ( -- )
  undisturbed  sp@ to sp-before  rp@ to rp-before
  find-range  highest 0= if exit then
  true to found                          \ there may be some from a search that failed
  search-tasks 0= if exit then           \ keep everything for now
  search-lists search-found sweep ;

\ ---- Taking a branch out of the tree. Its lists become siblings of the outermost one.

: home ( word -- list | 0 ) \ the list in whose memory a word is, if not the outermost
  0 begin next-wordlist dup while
    dup root-list <> if 2dup in-list? if nip exit then then
  repeat nip ;
\ Puts the words of a branch back in the lists whose memory they are in, from the last to
\ the first. EXPORT may have put them anywhere.
variable gathered  0 gathered !
: gather-from ( branch list -- )
  begin dup @ ?dup while                 \ branch link word
    dup home dup if 3 pick in-branch? then if
      dup @ 2 pick !  gathered @ over !  gathered !
    else nip then
  repeat 2drop ;
: put-back ( word -- )
  dup home begin 2dup @ u< while @ repeat  dup @ 2 pick !  ! ;
: gather-words ( branch -- )
  0 begin next-wordlist dup while 2dup gather-from repeat 2drop
  begin gathered @ ?dup while dup @ gathered !  put-back repeat ;

: set-sizes ( list -- ) \ each word goes on to the name of the next
  dup list-here @ swap begin @ dup while \ end word
    tuck word-start - size-shift lshift over set-flags  dup word-start swap
  repeat 2drop ;
: detach ( list -- )
  dup list-child @ begin ?dup while dup list-sibling @ swap recurse repeat
  dup set-sizes
  dup root-list replace-in-catch
  dup first-task task-line-list @ = if root-list first-task task-line-list ! then
  0 over list-name @ >body !             \ definitions may still have this word
  0 over list-name !  0 over list-parent !  0 over list-child !
  first-forgotten over list-sibling !  root-list list-sibling ! ;
: unlink-list ( list -- )
  dup list-parent @ list-child begin 2dup @ <> while @ list-sibling repeat
  swap list-sibling @ swap ! ;

\ ---- The command

: refuse ( word text length -- ) rot word-name 2swap error-about ;
: check-forgettable ( word -- )
  dup wordlist-name? 0= if s" is not a wordlist" refuse then
  dup >body @                            \ word branch
  dup system-list = if drop s" is needed by the system" refuse then
  current-wordlist over in-branch? if drop s" is in use; leave it first" refuse then
  this-task begin task-next @ dup this-task <> while
    dup task-list @ 2 pick in-branch? if 2drop s" is in use by another task" refuse then
  repeat 2drop drop ;
: others-define? ( -- flag )
  this-task begin task-next @ dup this-task <> while
    dup task-defining @ if drop true exit then
  repeat drop false ;

\ Taking words out of lists could change the one before an unfinished one.
: try-forget ( "name" -- done? )
  undisturbed others-define? if false exit then
  ' dup check-forgettable
  dup unlink-word  0 over !              \ it still is in memory that is searched
  >body @  dup gather-words  dup unlink-list  detach
  free-forgotten  1 definition-changes +!  true ;
: forget ( "name" -- )
  check-no-definition
  begin try-forget 0= while
    this-task task-alone @ abort" another task is defining a word"
    wait-turn
  repeat ;

\ Some words may have become unused since the last time.
: wordlist ( "name" -- ) free-forgotten new-wordlist ;

public forget wordlist
forth
