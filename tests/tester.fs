\ The words that all other test files use. They are typed first.
\ How the tests work is explained in doc/tests.html.

\ The OS has to start in the desktop, whose Forth window reads this. The tests are
\ for the text prompt, except where they say otherwise.
cr ." starts with the desktop: " canvas? 0 .r cr
\ expect: starts with the desktop: -1
console

\ T{ code -> results }T compares the stack that the code leaves with the results.
\ It only looks at what lies above the items that were there before.
variable failures  variable tests  variable start  variable got  create saved 256 allot
: T{ depth start ! 1 tests +! ;
: -> depth start @ - got ! got @ 0 ?do saved i cells + ! loop ;
: failed 1 failures +! cr ." wrong result in test " tests @ . ;
: }T depth start @ - got @ <> if failed else true got @ 0 ?do swap saved i cells + @ = and loop 0= if failed then then begin depth start @ > while drop repeat ;

\ Typed at the end of each file, for run-tests.py.
: report
  cr failures @ if failures @ . ." of " tests @ . ." tests FAILED" else tests @ . ." tests passed" then cr
  0 tests ! 0 failures ! ;

\ LOOK-INSIDE makes the internal words of the desktop, the files and the editor available,
\ without becoming a part of the program that SAVE writes.
create inner-lists 5 cells allot
file-words internals current-wordlist forth inner-lists !
ui-words internals current-wordlist forth inner-lists 1 cells + !
gui-words internals current-wordlist forth inner-lists 2 cells + !
editor-words internals current-wordlist forth inner-lists 3 cells + !
explorer-words internals current-wordlist forth inner-lists 4 cells + !
default-words
: look-inside definition-changes @ 5 0 do inner-lists i cells + @ enter-wordlist loop definition-changes ! ;

\ Writes over all memory that is free, to see that nothing needs it any more.
: overwrite 0 600 0 do 1 pages tuck ! loop begin dup while dup @ over 4096 $ff fill swap 1 free-pages repeat drop ;

\ Waits for the end of a task.
: finish ( task -- ) begin dup task-exists? while pause repeat drop ;

\ After a restart, "load tester" brings these words back.
save tester
new
