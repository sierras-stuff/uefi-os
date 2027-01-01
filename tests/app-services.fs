\ What the desktop does for applications: commands, texts to run, other applications, questions and notes. The
\ processes here have no windows, and jobs are run by hand where the desktop would leave them to the first task.
new
look-inside system-words internals gui-words internals
first-process @ constant before
: run-job ( -- ) job @ 0 job ! dup 0= abort" there is no job" execute ;
: with-right ( -- process ) process may-command over process-rights ! ;
\ A process only knows the words from before it, so each group begins with new ones.
0 value plain  0 value allowed
: end-both ( -- ) plain ?dup if end-process then  allowed ?dup if end-process then ;
: new-both ( -- ) end-both  process to plain  with-right to allowed ;

\ A command needs permission. It is typed into the Forth window, so it has to be one short line.
: enter-six s" 6 constant six" enter-line ;
: enter-long s"  " drop 201 enter-line ;
create two-lines char 1 c, 10 c, char 2 c,
: enter-two two-lines 3 enter-line ;
: enter-wrong 16 10 enter-line ;
new-both
0 0 ' enter-six plain in-process
\ expect: error: this application may not run commands
T{ job @ -> 0 }T
0 0 ' enter-six allowed in-process
T{ job @ ' run-command = history-count 1- history-line s" 6 constant six" text= -> true true }T
\ Only one at a time
0 0 ' enter-six allowed in-process
\ expect: error: a command is still running
cr run-job
\ expect: 6 constant six  ok
T{ six -> 6 }T
0 0 ' enter-long allowed in-process
\ expect: error: a command can have up to 200 characters
0 0 ' enter-two allowed in-process
\ expect: error: a command is one line
\ An address that the process does not have is an error there.
0 0 ' enter-wrong allowed in-process
\ expect some error
T{ job @ -> 0 }T
\ The lines that were entered, and typed keys, are only for those that may run commands.
: last-entered lines-entered 1- entered-line swap drop ;
: too-far lines-entered entered-line ;
: take-key 1 typed-key ;
: complete-it s" 1 some-co" 9 complete-line >r >r swap drop r> r> ;
new-both
: some-command ;
new-both
T{ 0 1 ' last-entered allowed in-process history-count 1- history-line nip = -> true }T
0 1 ' last-entered plain in-process
\ expect: error: this application may not run commands
0 2 ' too-far allowed in-process
\ expect: error: there is no such line
0 1 ' take-key plain in-process
\ expect: error: this application may not run commands
\ Without the focus, there are no keys.
T{ 0 1 ' take-key allowed in-process -> 0 }T
T{ 0 3 ' complete-it allowed in-process -> 15 15 false }T
\ Windows get the permission by name, for their next process.
: some-app ;
T{ ' some-app may-command? ' some-app allow-commands ' some-app may-command? -> false true }T
' some-app new-app
T{ ' some-app own-host host-process @ process-rights @ -> may-command }T
' some-app end-own

\ A text that runs in the kernel. The word gets -1, or the place of the error.
variable ran-to
: ran ( offset -- ) ran-to ! ;
: run-good s" : seven 7 ;" s" good" ['] ran run-text  own-text-runs? ;
: run-wrong s" 1 drop no-such-word" s" wrong" ['] ran run-text ;
: run-half s" : half" s" half" ['] ran run-text ;
new-both
: ran-there ( -- n ) ran-to allowed get-value ;
0 0 ' run-wrong plain in-process
\ expect: error: this application may not run commands
T{ 0 1 ' run-good allowed in-process allowed runs-text-of? plain runs-text-of? -> true true false }T
cr run-job
\ expect: running good
T{ seven ran-there ran-to @ -> 7 -1 0 }T
0 0 ' run-wrong allowed in-process  run-job
\ expect: error: no-such-word is not defined
T{ ran-there -> 19 }T
0 0 ' run-half allowed in-process  run-job
\ expect: error: the last definition is not finished
[
T{ allowed runs-text-of? -> false }T
\ The kernel can do the same.
s" : eight 8 ;" s" here" ' ran run-text  run-job
T{ eight ran-to @ -> 8 -1 }T
\ If the process ends before the text, nobody is told.
with-right constant short-lived
T{ 0 1 ' run-good short-lived in-process -> true }T
short-lived end-process
run-job
T{ seven -> 7 }T

\ Another application, by its name, and a text for the one that can open it
variable started-with
: start-it ( -- ) 1 started-with +! ;
: starter ( xt -- ) execute ;
' start-it ' starter s" Test starts" register
create opened-text 64 allot
: open-it ( text length -- ) opened-text place-text ;
: start-test s" Test starts" start-application ;
: open-test s" pear" s" Test starts" open-with ;
: start-missing s" No such" start-application ;
new-both
0 0 ' start-test plain in-process
T{ started-with @ -> 1 }T
0 0 ' open-test plain in-process
\ expect: error: that application cannot open anything
' open-it s" Test starts" opens-with
0 0 ' open-test plain in-process
T{ opened-text count s" pear" text= -> true }T
0 0 ' start-missing plain in-process
\ expect: error: there is no application of that name
drop-app Test starts

\ Questions at any time
create chosen-name 64 allot  variable choice
: chose ( name length choice -- flag ) choice ! chosen-name place-text true ;
: ask-name s" Which name?" s" This|None" true ['] chose ask-user ;
5 choice !
new-both
0 0 ' ask-name plain in-process
cr run-job
1plum
\ expect: Which name?
T{ choice plain get-value choice @ -> 0 5 }T
T{ chosen-name 256 plain from-process drop dup count s" plum" text= swap 256 free-file -> true }T

\ Notes stay when the process has ended. Another one can read them, and so can the kernel.
: write-note s" some state" s" Test" keep-note ;
: note-right? s" Test" note s" some state" text= ;
new-both
0 0 ' write-note plain in-process
T{ 0 1 ' note-right? allowed in-process note-right? s" Tes" note nip -> true true 0 }T
s" other" s" Test" keep-note
T{ s" Test" note s" other" text= -> true }T
here 1001 s" Test" keep-note
\ expect: error: that is too long for a note
s" x" s" " keep-note
\ expect: error: a note needs a name of 1 to 31 characters
\ There can be any number of notes.
: many-notes 40 0 do s" n" i n>text keep-note loop ;
T{ many-notes s" Test" note nip s" 0" note nip s" 39" note nip -> 5 1 1 }T

end-both
T{ first-process @ before = job @ -> true 0 }T

\ Values of an application, which each of its windows gets before a frame. Loading a program again replaces the
\ old versions of its words, so the lists do not fill up.
new
look-inside
true canvas
0 value tally  publish tally
100 100 200 200 window: tally-frame
variable tally-seen
: tally-app s" Tally" tally-frame window  tally tally-seen ! ;
' tally-app allow-commands
' tally-app new-app
: tally-host ( -- host ) ['] tally-app own-host ;
: tally-there ( -- n )
  begin-hosts tally-host host-process @ wait-for-process tally-host show-host  tally-seen tally-host host-process @ get-value ;
T{ tally-there 5 to tally tally-there -> 0 5 }T
tally-host constant old-host  tally-seen constant old-seen
shared-count constant count-before  command-app-count constant apps-before
0 value tally  publish tally
: tally-app ;
' tally-app allow-commands
T{ command-app-count apps-before = shared-count count-before = ' tally-app may-command? -> true true true }T
\ The window that is open does not know the new value. It is drawn all the same.
9 to tally
T{ begin-hosts old-host host-process @ wait-for-process old-host show-host old-seen old-host host-process @ get-value -> 5 }T
old-host end-host
false canvas page
