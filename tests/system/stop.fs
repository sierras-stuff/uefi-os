\ Turning off: the signal that every process gets first, and questions to the user.
new
look-inside

\ The answer is a flag. Without a word for signals, a process agrees.
: agree ( signal -- flag ) stop-signal = ;
: refuse ( signal -- flag ) drop false ;
: fail-to-answer ( signal -- flag ) drop 0 @ ;
: hang ( signal -- flag ) begin again ;
: second-answer ( name length choice -- flag ) nip nip 0= ;
: first-answer ( name length choice -- flag )
  if 2drop false exit then
  cr ." the name is " type cr  s" Really?" s" Yes|No" false ['] second-answer ask-user  false ;
: ask-both ( signal -- flag ) drop s" What name?" s" Use it|Cancel" true ['] first-answer ask-user true ;
: with-handler ( xt -- process ) process >r  1 0 ['] on-signal r@ in-process r> ;
T{ process dup stop-signal swap send-signal swap end-process -> true }T
' agree with-handler constant agreeing
T{ stop-signal agreeing send-signal  2 agreeing send-signal -> true false }T
T{ processes-ready? -> true }T
' refuse with-handler constant refusing
T{ processes-ready? processes-ready? -> false false }T
refusing end-process
T{ processes-ready? -> true }T

\ PROCESSES shows them with their words. One that has ended cannot be used.
processes
stop-signal refusing send-signal
\ expect: error: there is no such process
refusing end-process
\ expect: error: there is no such process

\ A question, and another one after the answer. Esc is the last choice.
' ask-both with-handler constant asker
cr processes-ready? cr ." ready: " . cr
1some name
1
\ expect: What name?
\ expect: 1 Use it  2 Cancel  1 
\ expect: the name is some name
\ expect: Really?
\ expect: ready: -1 
cr processes-ready? cr ." after no: " . cr
1some name
2
\ expect: after no: 0 
cr processes-ready? cr ." after esc: " . cr
\ press: escape
\ expect: after esc: 0 
\ Other keys do nothing.
cr processes-ready? cr ." after others: " . cr
0x32
\ expect: after others: 0 
\ Ctrl-C at the question stops the command, and the process is asked again the next time.
cr ." question" cr processes-ready?
\ until: What name?
\ wait: 0.2
\ press: ctrl-c
\ until: stopped
T{ asker process-ready @ -> 0 }T
\ Without a signal, the question is a job for the first task.
1 1 1 ' ask-both asker in-process
: run-job ( -- ) job @ 0 job ! dup 0= abort" there is no job" execute ;
drop cr run-job
1other name
1
\ expect: the name is other name
\ While that waits, or another command runs, nobody can be asked.
1 1 1 ' ask-both asker in-process drop
1 1 1 ' ask-both asker in-process
\ expect: error: a command is still running
\ If the process has ended before, there is no question.
asker end-process
T{ run-job job @ -> 0 }T
s" ?" s" Yes" false 0 ask-user
\ expect: error: only a process can ask
0 on-signal
\ expect: error: only a process can get signals

\ A process that cannot answer does not keep the computer on forever.
' fail-to-answer with-handler constant broken
cr processes-ready? drop
\ expect some error
\ expect: A process could not get ready. Do this again to go on without it.
T{ processes-ready? -> true }T
broken end-process
' hang with-handler constant hanging
cr ." hangs" cr processes-ready? drop
\ until: hangs
\ wait: 0.3
\ press: ctrl-c
\ until: A process could not get ready. Do this again to go on without it.
T{ processes-ready? -> true }T
hanging end-process
agreeing end-process

\ What was defined at the prompt
new
look-inside
T{ program-ready? may-stop? -> true true }T
default-words
: precious 5 ;
look-inside
cr may-stop? .
2
\ expect: Save what was defined at the prompt?
cr program-ready? .
1tester
1precious-file
\ expect: error: that file exists already; load or delete it first
T{ program-changed? s" precious-file" file-exists? -> false true }T
T{ program-ready? -> true }T
\ Now it has a name, so there is only the choice.
default-words
: precious2 6 ;
look-inside
cr program-ready? .
1
T{ program-changed? -> false }T
new
delete precious-file
look-inside

\ The dialog on the desktop, with a simulated mouse and keys. Windows below get neither.
true canvas
: dialog-with ( key -- ) to ui-key hold-windows draw-question 0 to ui-key ;
: prepare ( name? -- ) >r s" A question" s" Save|Don't save|Cancel" r> set-question ;
: choice-text ( n -- text length ) question-choices rot nth-choice ;
T{ false prepare question-choices choice-count last-choice 1 choice-text s" Don't save" text= -> 3 2 true }T
T{ 0 choice-text s" Save" text= 2 choice-text s" Cancel" text= -> true true }T
0 value other-focus  123 to focus
open-dialog
T{ 0 dialog-with top-window dialog-frame = focus dialog-frame = dialog-choice -> true true -1 }T
T{ key-enter dialog-with dialog-choice -> 0 }T
open-dialog  T{ key-escape dialog-with dialog-choice -> 2 }T
\ The second button: the first frame notes the press, the second one the release.
open-dialog
: on-second dialog-frame window-x @ 16 + 4 2 + text-width + 16 + 10 + dialog-frame window-y @ title-height + 160 48 - + 10 + ;
: click-second
  on-second 2dup to press-y to press-x to mouse-y to mouse-x
  dialog-frame to press-window true to mouse-pressed 0 dialog-with false to mouse-pressed true to mouse-released 0 dialog-with false to mouse-released ;
T{ click-second dialog-choice -> 1 }T
close-dialog
\ With a field, keys go there, and Enter is still the first choice. The name gets the folder
\ that the list shows.
s" " go-to
true prepare open-dialog
char a dialog-with char b dialog-with
T{ focus dialog-name = dialog-choice dialog-name field-text s" ab" text= -> true -1 true }T
T{ key-enter dialog-with dialog-choice dialog-path count s" ab" text= -> 0 true }T
close-dialog
T{ dialog-open -> false }T
\ The arrows choose from the list. A name that ends like a folder goes there instead, and
\ Backspace in the empty field goes up.
: field? ( text length -- flag ) dialog-name field-text text= ;
: shown? ( text length -- flag ) fx-path count text= ;
s" 1" s" shared:aaa" write-file
s" shared:" go-to
open-dialog dialog-name clear-field
\ Folders come first, and there are three.
key-page-up dialog-with key-down dialog-with key-down dialog-with key-down dialog-with
T{ s" aaa" field? dialog-choice -> true -1 }T
s" 2:" dialog-name set-field key-enter dialog-with
T{ dialog-choice s" " field? s" 2:" shown? -> -1 true true }T
key-page-up dialog-with key-down dialog-with
T{ s" docs/" field? -> true }T
key-enter dialog-with
T{ s" 2:docs" shown? dialog-choice -> true -1 }T
char x dialog-with key-enter dialog-with
T{ dialog-choice dialog-path count s" 2:docs/x" text= -> 0 true }T
-1 to dialog-choice  dialog-name clear-field  key-backspace dialog-with
T{ s" 2:" shown? -> true }T
key-backspace dialog-with
T{ fx-disks? -> true }T
s" shared:" dialog-name set-field key-enter dialog-with
T{ s" shared:" shown? fx-disks? -> true false }T
\ Another path does not depend on the list.
s" 3:docs/y" dialog-name set-field
T{ key-enter dialog-with s" shared:" shown? dialog-path count s" 3:docs/y" text= -> true true }T
close-dialog
\ Ctrl-F or the button takes what is in the field as a query, and the list shows the files.
s" 1" s" one" write-file  s" one" s" kind=dialog" 2swap set-attributes
s" 2" s" two" write-file  s" two" s" kind=dialog" 2swap set-attributes
true prepare open-dialog
s" kind=dialog reverse:name" dialog-name set-field key-find dialog-with
T{ s" " field? dialog-choice fx-count fx-title s" Found: kind=dialog reverse:name" text= -> true -1 2 true }T
key-page-up dialog-with
T{ s" two" field? -> true }T
key-down dialog-with
T{ s" one" field? -> true }T
T{ key-enter dialog-with dialog-choice dialog-path count s" one" text= -> 0 true }T
close-dialog
\ The next dialog shows a folder again. A query without results stays in the field, and so does a wrong one.
open-dialog
T{ fx-query c@ s" " shown? fx-count 2 > -> 0 true true }T
s" kind=dialogs" dialog-name set-field key-find dialog-with
T{ s" kind=dialogs" field? fx-count fx-status count s" 0 files found" text= -> true 0 true }T
s" kind=dialog or" dialog-name set-field key-find dialog-with
\ expect: error: there has to be a term on both sides of or
T{ s" kind=dialog or" field? fx-count fx-status c@ 0> -> true 0 true }T
\ Up, or Backspace in the empty field, shows all files. Then the button:
dialog-name clear-field key-backspace dialog-with
T{ fx-query c@ fx-count 2 > -> 0 true }T
: on-find ( -- x y ) dialog-frame window-x @ fx-columns text-width + 82 +  dialog-frame window-y @ title-height + 128 + ;
: click-find
  on-find 2dup to press-y to press-x to mouse-y to mouse-x
  dialog-frame to press-window true to mouse-pressed 0 dialog-with false to mouse-pressed
  true to mouse-released 0 dialog-with false to mouse-released ;
s" kind=dialog" dialog-name set-field click-find
T{ fx-count s" " field? -> 2 true }T
close-dialog
delete one
delete two
delete shared:aaa
false canvas page

\ On the real desktop, the task that draws it asks, and the answer goes back to the command.
: ask-there s" Which one?" s" First|Second|Third" false ask nip nip cr ." it was " . cr ;
gui
ask-there
\ wait: 0.5
\ press: escape
\ until: it was 2 
\ The window passes this key on to the command before the dialog opens, which gets it nevertheless.
: ask-later 400 ms ask-there ." after all" cr ;
ask-later
\ wait: 0.1
\ press: escape
\ until: after all
console
