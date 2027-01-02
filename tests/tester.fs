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

\ Tests of the editor and of files run words of the editor in the kernel. The system does not have them, as the
\ process of each window loads its own.
include libraries/documents/main.fs
include applications/files/editor/main.fs
default-words
\ LOOK-INSIDE makes these available, and the internal words of the desktop and the files,
\ without becoming a part of the program that SAVE writes.
create inner-lists 6 cells allot
file-words internals current-wordlist forth inner-lists !
ui-words internals current-wordlist forth inner-lists 1 cells + !
gui-words internals current-wordlist forth inner-lists 2 cells + !
editor-words internals current-wordlist forth inner-lists 3 cells + !
desktop-words internals current-wordlist forth inner-lists 4 cells + !
document-words internals current-wordlist forth inner-lists 5 cells + !
default-words
: look-inside definition-changes @ 6 0 do inner-lists i cells + @ enter-wordlist loop definition-changes ! ;

\ Opens the window of an application whose words are in the kernel. The first word prepares its variables in the process.
look-inside forth
: open-prepared ( xt xt -- ) 
  { prepare xt }  xt own-host 0= if  xt new-app  0 0 prepare xt own-host host-process @ in-process  then  xt show-window ;
default-words

\ The network has a process, in which its variables are. TEST-NETWORK starts it again with one more request,
\ and THERE makes that: it runs a word there, which has to be defined before TEST-NETWORK.
net-words internals system-words internals
create there-text 20 cells allot
: there-reply { text length | out n -- text length n }
  text cell+ @ dup to out to n
  text 16 + @ 0 ?do text 24 + i cells + @ loop  text @ execute
  begin n while -1 +to n there-text n cells + ! repeat  there-text out cells 0 ;
: tested-reply dup 1000 = if drop there-reply else network-reply then ;
: run-tested ['] tested-reply network-loop ;
: there ( i*x in out xt -- j*x )
  { in out xt | n } in to n
  begin n while -1 +to n there-text 24 + n cells + ! repeat
  xt there-text !  out there-text cell+ !  in there-text 16 + !
  there-text in 3 + cells 1000 network-server ask-server 2drop
  out 0 ?do dup i cells + @ swap loop drop ;
: there@ ( value -- n ) >r 0 1 r> there ;
: there! ( n value -- ) >body 2 0 ['] ! there ;
: test-network network-server stop-server  ['] run-tested network-server server-main ! ;
: normal-network network-server stop-server  ['] run-network network-server server-main ! ;
default-words

\ Writes over all memory that is free, to see that nothing needs it any more.
: overwrite 0 600 0 do 1 pages tuck ! loop begin dup while dup @ over 4096 $ff fill swap 1 free-pages repeat drop ;

\ Waits for the end of a task.
: finish ( task -- ) begin dup task-exists? while pause repeat drop ;

\ After a restart, "load tester" brings these words back.
save tester
new
