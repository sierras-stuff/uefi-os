\ The editor. ED-KEY gets the keys, so that no window is needed.
new
look-inside
\ Here its words run in the kernel, so that the tests can use its variables. What the commands DISCARD and EDIT-AS do
\ in a window is done by ED-RELOAD and ED-RENAME.
ed-init
: name-it ( "name" -- ) file-name doc-rename ;
\ What the first task would run
: run-job ( -- ) job @ 0 job ! dup 0= abort" there is no job" execute ;
: keys over + swap ?do i c@ ed-key loop ;

\ Typing and deleting. The text is what was typed, without the gap that the editor
\ keeps at the cursor.
s" notes" doc-open
s" : two" keys key-enter ed-key s" 2 ;" keys
T{ ed-lines ed-cursor doc-changed -> 2 9 true }T
key-up ed-key key-home ed-key char X ed-key key-delete ed-key
T{ ed-text ed-length s" X two" text= ed-text 5 s" X two" text= -> false true }T
key-backspace ed-key char : ed-key

\ Moving over a short line keeps the column.
key-end ed-key key-down ed-key
T{ cursor-line cursor-column -> 1 3 }T
key-up ed-key
T{ cursor-line cursor-column -> 0 5 }T

\ Keys with Shift select, in both directions. Left and Right without it go to that end
\ of the selection, and other keys leave it from where the cursor is.
\ In the texts below, | stands for the end of a line.
: lines ( text length -- text length ) 2dup over + swap ?do i c@ [char] | = if 10 i c! then loop ;
: text? ( text length -- flag ) ed-text ed-length text= ;
: shift ( key -- ) key-shift + ed-key ;
: selected ( -- text length ) selection over - swap ed-at swap ;
key-home ed-key key-right shift key-right shift
T{ s" : " selected text= selection -> true 0 2 }T
key-right ed-key
T{ selected? ed-cursor -> false 2 }T
key-end shift key-left ed-key
T{ selected? ed-cursor -> false 2 }T
key-down shift
T{ selection cursor-line -> 2 8 1 }T
key-home shift
T{ selection -> 2 6 }T
key-up ed-key
T{ selected? cursor-line -> false 0 }T

\ Copying leaves the text alone, and pasting replaces what is selected. The clipboard
\ keeps its text for the next time.
key-home ed-key key-end shift key-copy ed-key
T{ clipboard clip-length s" : two" text= s" : two|2 ;" lines text? -> true true }T
key-right ed-key key-paste ed-key key-paste ed-key
T{ s" : two: two: two|2 ;" lines text? ed-cursor -> true 15 }T
key-undo ed-key key-undo ed-key
key-home ed-key key-end shift key-cut ed-key
T{ s" |2 ;" lines text? selected? ed-cursor -> true false 0 }T
\ Shift-Delete cuts, too. Cutting nothing keeps the clipboard.
key-cut ed-key key-delete shift key-paste ed-key
T{ s" : two|2 ;" lines text? -> true }T
\ Typing and deleting replace the selection, too.
key-home shift s" ab" keys
T{ s" ab|2 ;" lines text? -> true }T
key-home shift key-backspace ed-key
T{ s" |2 ;" lines text? -> true }T

\ Undo takes back one step: all that was typed in a row, or a replaced selection with
\ what replaced it. Redo repeats it.
key-undo ed-key
T{ s" ab|2 ;" lines text? ed-cursor -> true 2 }T
key-undo ed-key
T{ s" : two|2 ;" lines text? -> true }T
key-redo ed-key
T{ s" ab|2 ;" lines text? ed-cursor -> true 2 }T
\ Moving the cursor starts a new step, and so does deleting after typing.
s" cd" keys key-left ed-key s" x" keys key-backspace ed-key key-backspace ed-key
T{ s" abd|2 ;" lines text? -> true }T
key-undo ed-key
T{ s" abcxd|2 ;" lines text? -> true }T
key-undo ed-key
T{ s" abcd|2 ;" lines text? -> true }T
\ After a new change, there is nothing to redo.
s" y" keys key-redo ed-key
T{ doc-status count s" there is nothing to redo" text= changes-done changes-made = -> true true }T
\ Back to the beginning
: undo-all begin changes-done while key-undo ed-key repeat ;
undo-all
T{ ed-length ed-cursor -> 0 0 }T
key-undo ed-key
T{ doc-status count s" there is nothing to undo" text= -> true }T
\ And forward to the end: all changes are still there.
: redo-all begin changes-done changes-made < while key-redo ed-key repeat ;
redo-all
T{ s" abcyd|2 ;" lines text? -> true }T

\ Random keys, then undo and redo of everything. The checksum of the text has to be the
\ same as before.
variable seed  1 seed !
: random ( n -- 0..n-1 ) seed @ 1103515245 * 12345 + $7fffffff and dup seed ! 8 rshift swap mod ;
create some-keys
  key-left c, key-right c, key-up c, key-down c, key-home c, key-end c, key-enter c, key-backspace c,
  key-delete c, key-cut c, key-copy c, key-paste c, key-undo c, key-redo c, char a c, char b c,
  key-left key-shift + c, key-right key-shift + c, key-up key-shift + c, key-down key-shift + c,
: sum ( -- n ) 0 ed-length 0 ?do 31 * ed-text i + c@ + loop ;
: random-keys 0 ?do 20 random some-keys + c@ ed-key loop ;
: there-and-back ( -- flag ) redo-all sum ed-length undo-all redo-all ed-length = swap sum = and ;
3000 random-keys
T{ there-and-back -> true }T

\ The list of changes grows, and undo goes back to the start. Each round makes two steps.
: fill-list 20000 0 do [char] a ed-type end-step key-backspace ed-key loop ;
forget-changes fill-list
T{ changes-done there-and-back -> 40000 true }T
\ The same with long pieces of text, which need much space for the characters
: all 0 to ed-mark ed-length to ed-cursor ;
: to-end ed-length to ed-cursor select-none ;
: double to-end all key-copy ed-key to-end key-paste ed-key ;
s" 12345678|" lines ed-text swap move 9 to ed-length forget-changes to-end
: grow begin ed-length 150000 < while double repeat ; grow
T{ ed-length -> 294912 }T
all key-copy ed-key to-end
: paste-often 12 0 do all key-paste ed-key loop ; paste-often
T{ changed-text-end 24 ed-length * >= there-and-back -> true true }T

\ Without enough memory, nothing is changed.
T{ 1 40 lshift 0 room-for? ed-length -> false 294912 }T
\ expect: error: there is not enough memory

\ The Forth window pastes the same text, as one line.
30 field: line
s" one|two" lines clip!  line to field  key-paste edit-field
T{ line field-text s" one two" text= -> true }T

\ Opening another file forgets the changes, but opening the same one does not.
s" : two|2 ;" lines ed-text swap move 9 to ed-length forget-changes to-end

\ Another file cannot replace unsaved text. After saving, the text can be run.
s" other" doc-open
\ expect: error: there are unsaved changes; save or discard them
doc-store
T{ doc-changed s" notes" read-file 2dup + 1- c@ -rot free-file -> false 10 }T
ed-run run-job
T{ two -> 2 }T
char x ed-key doc-store s" notes" doc-open
T{ changes-done 0> -> true }T
key-undo ed-key doc-store

\ Neither the editor nor SAVE may overwrite what the other wrote.
new
load notes
look-inside
key-end ed-key char ! ed-key doc-store
: three 3 ;
save
\ expect: error: that file was changed elsewhere; use another name
save notes2
char ! ed-key
s" from elsewhere" s" notes" write-file
doc-store
\ expect: error: the file was changed elsewhere; save it under another name
doc-reload
T{ ed-text ed-length s" from elsewhere" text= doc-changed -> true false }T

\ An error moves the cursor to its place in the text.
key-end ed-key key-enter ed-key s" 1 drop missing 2" keys
ed-run run-job
\ expect: error: from is not defined
T{ cursor-line cursor-column -> 0 4 }T
\ The same behind a line with an empty comment
s" \|missing3 2" lines ed-text swap move 12 to ed-length
ed-run run-job
\ expect: error: missing3 is not defined
T{ cursor-line cursor-column -> 1 8 }T

\ When the system stops, only a text that has changed matters, and not an empty new one.
T{ doc-unsaved? doc-reload doc-unsaved? -> true false }T

\ Without a file, the text can be typed first. ED-RENAME gives it a name.
0 doc-name c!
doc-reload
T{ ed-length doc-changed -> 0 false }T
s" text" keys doc-store
\ expect: error: the file has no name yet
name-it notes3
doc-store
T{ s" notes3" read-file dup -rot free-file -> 5 }T
delete notes3
delete notes
delete notes2

\ Finding text, forward and backward. Both go on at the other end, and capital letters do
\ not matter. A match is selected.
s" Pear apple|pear PEAR|a pea" lines dup to ed-length ed-text swap move  forget-changes
: find: ( text length -- ) find-field set-field ;
: at-start 0 to ed-cursor select-none ;
at-start s" pear" find:
T{ find-next selection find-next selection find-next selection -> 0 4 11 15 16 20 }T
T{ find-next selection doc-status count s" went on from the start" text= -> 0 4 true }T
T{ find-previous selection doc-status count s" went on from the end" text= -> 16 20 true }T
T{ find-previous selection doc-status c@ -> 11 15 0 }T
s" plum" find:
T{ find-next selection doc-status count s" not found" text= -> 11 15 true }T
T{ find-previous selection -> 11 15 }T
s" " find:
T{ find-next find-previous selection -> 11 15 }T
\ At the very end, longer than the text, and in no text
s" pea" find: at-start
T{ find-previous selection -> 23 26 }T
s" a pea and more than the whole text has room for" find:
T{ find-next selection -> 23 26 }T
0 to ed-length at-start
T{ find-next find-previous selection -> 0 0 }T

\ Typing in the field finds at once, from where the cursor was. A longer text can still be
\ found at the same place. Deleting characters goes back.
s" pet pear peas" dup to ed-length ed-text swap move  at-start
: in-field over + swap ?do i c@ typed-in-field loop ;
key-find ed-key
T{ focus find-field = -> true }T
s" pea" in-field
T{ selection sought s" pea" text= -> 4 7 true }T
s" s" in-field
T{ selection -> 9 13 }T
key-backspace typed-in-field
T{ selection -> 4 7 }T
\ After a jump, it goes on from there, and moving in the field does not search.
T{ key-enter find-key selection -> true 9 12 }T
T{ key-left typed-in-field selection -> 9 12 }T
T{ char x find-key key-up find-key selection -> false true 4 7 }T
key-clear typed-in-field
T{ ed-cursor selected? -> 4 false }T
\ Escape returns to the text. Ctrl-F takes what is selected, and typing replaces that.
T{ key-escape find-key text-focus? -> true true }T
0 to ed-mark 3 to ed-cursor  key-find ed-key
T{ sought s" pet" text= -> true }T
key-enter find-key drop  key-find-next ed-key  key-find ed-key  s" r" in-field
T{ sought s" r" text= selection -> true 7 8 }T
\ It does not take several lines.
s" one|two" lines dup to ed-length ed-text swap move  0 to ed-mark ed-length to ed-cursor  key-find ed-key
T{ sought s" r" text= -> true }T
editor-frame to focus  0 to ed-length at-start  forget-changes  false to doc-changed

\ Replacing the match that is selected, and going to the next one. Without one, it only goes there.
: text: ( text length -- ) lines dup to ed-length ed-text swap move  at-start  forget-changes ;
: with: ( text length -- ) replace-field set-field ;
s" a pear, a Pear|pear" text:  s" pear" find:  s" fig" with:
T{ replace-next s" a pear, a Pear|pear" lines text? selection -> true 2 6 }T
T{ replace-next s" a fig, a Pear|pear" lines text? selection -> true 9 13 }T
T{ find-next replace-next s" a fig, a Pear|fig" lines text? -> true }T

\ Replacing all of them is one step for undo. The new text can have the old one in it, be
\ longer, or be empty.
: status? ( text length -- flag ) doc-status count text= ;
s" a pear, a Pear|pear." text:
replace-all
T{ s" a fig, a fig|fig." lines text? s" replaced 3" status? cursor-line cursor-column -> true true 1 3 }T
ed-undo
T{ s" a pear, a Pear|pear." lines text? changes-done -> true 0 }T
ed-redo
T{ s" a fig, a fig|fig." lines text? -> true }T
s" aaaa" text:  s" aa" find:  s" xaax" with:  replace-all
T{ s" xaaxxaax" text? -> true }T
s" xx" find:  s" " with:  replace-all
T{ s" xaaaax" text? s" replaced 1" status? -> true true }T
s" xaaaax" find:  replace-all
T{ ed-length s" replaced 1" status? ed-undo s" xaaaax" text? -> 0 true true }T
s" plum" find:  replace-all
T{ s" not found" status? s" xaaaax" text? -> true true }T
s" " find:  replace-all
T{ s" there is nothing to look for" status? -> true }T
\ A long text, which becomes longer
: many-z ( n -- ) dup ed-memory need-memory over [char] z fill  to ed-length ;
200000 many-z  at-start forget-changes
s" z" find:  s" y" with:  replace-all
T{ ed-length 0 ed-at c@ 199999 ed-at c@ -> 200000 char y char y }T
s" y" find:  s" yy" with:
replace-all
T{ s" replaced 200000" status? ed-length 399999 ed-at c@ ed-undo ed-length -> true 400000 char y 200000 }T

\ The dialogs. Tab goes from one field to the other, and Enter in the second one replaces.
s" one two one" text:  close-ed-dialog  s" one" find:
key-replace ed-key
T{ ed-dialog focus find-field = -> replace-dialog true }T
9 find-key drop
T{ focus replace-field = -> true }T
s" six" with:  find-next  key-enter find-key drop
T{ s" six two one" text? selection -> true 8 11 }T
9 find-key drop  key-enter find-key drop
T{ focus find-field = s" six two one" text? -> true true }T
key-undo find-key drop
T{ s" one two one" text? -> true }T
key-find find-key drop
T{ ed-dialog find-dialog = -> true }T
\ Going to a line. One that does not exist is the last one, and other characters do not count.
s" a|b|c" text:  start-line
T{ ed-dialog focus line-field = -> line-dialog true }T
: line: ( text length -- line ) start-line line-field set-field go-to-line cursor-line 1+ ;
T{ s" 2" line: s" 99" line: s" " line: s" x3" line: s" 99999999999999999999999" line: -> 2 3 1 3 3 }T
T{ ed-dialog text-focus? -> no-dialog true }T
0 to ed-length at-start  forget-changes  false to doc-changed  s" " find:

\ From here on, the editor is an application in processes, as it is for users. Each has loaded the program itself, so its
\ words have other addresses than those above. AT-EDITOR runs a text in the window that was used last.
0 to ed-length
s" Editor" check-application entry-word @ constant editor
: current ( -- window ) editor last-window ;
: current-process ( -- process ) current window-process ;
create order 200 allot
: at-editor { text length out -- j*x }
  s" editor-words internals document-words internals " order place-text  text length order append-text
  order count current-process mail  2 out ['] evaluate current-process in-process ;
: open ( name length -- ) s" Editor" open-with ;
: close-all ( -- ) place-room 0 do i nth-place editor window-of? if i nth-place close-window then loop ;
: ed-fetch ( address length -- text length ) current-process from-process ;
: ed-job ( -- ) s" ed-run" 0 at-editor run-job ;
create key-order 40 allot
: key-there ( key -- ) n>text key-order place-text  s"  ed-key" key-order append-text  key-order count 0 at-editor ;
: keys-there ( text length -- ) over + swap ?do i c@ key-there loop ;
: there? ( text length -- flag ) s" ed-contents" 2 at-editor ed-fetch 2dup >r >r text= r> r> free-file ;
: cursor-there ( -- line column ) s" cursor-line cursor-column" 2 at-editor ;
: unsaved-there? ( -- flag ) s" doc-unsaved?" 1 at-editor ;
s" : six 6 ;" s" notes" write-file
s" notes" open
T{ s" : six 6 ;" there? ed-length unsaved-there? -> true 0 false }T
key-end key-there s"  six" keys-there
T{ s" : six 6 ; six" there? unsaved-there? -> true true }T
\ An error there is one here.
edit-as notes
\ expect: error: that file exists already
\ When the system stops, the editor asks. 3 is Cancel, 2 does not save, and 1 does.
cr processes-ready? .
3
\ expect: Save the changes in notes?
\ expect: 1 Save  2 Don't save  3 Cancel  3 
\ expect: 0  ok
T{ unsaved-there? s" notes" read-file nip -> true 9 }T
cr processes-ready? .
2
T{ unsaved-there? -> true }T
cr processes-ready? .
1
\ expect: Save the changes in notes?
\ expect: Save the changes in notes?
T{ s" notes" read-file dup -rot free-file unsaved-there? -> 14 false }T

\ The clipboard is the same for all.
key-home key-there key-end key-shift + key-there key-copy key-there
T{ clipboard clip-length s" : six 6 ; six" text= -> true }T
s" 7 +" clip!  key-end key-there key-paste key-there
T{ s" : six 6 ; six7 +|" lines there? -> true }T
key-undo key-there

\ Running the text happens here, so its definitions are here.
cr ed-job
\ expect: running notes
T{ six -> 6 }T
drop
s" |1 drop no-such-word|" lines keys-there
ed-job
\ expect: error: no-such-word is not defined
T{ cursor-there -> 1 19 }T
discard
T{ s" : six 6 ; six|" lines there? -> true }T

\ A long text, there and back
300000 constant long-size
here long-size allot  dup long-size char z fill  dup long-size s" large" write-file  drop
s" large" open
T{ s" ed-contents" 2 at-editor ed-fetch 2dup checksum -rot tuck free-file -> here long-size - long-size checksum long-size }T
long-size negate allot
current close-window
delete large

\ If its process is destroyed, everything else goes on, and the window can be closed.
create garbage 512 allot  garbage 512 $ff fill
: break-it ( -- )
  garbage s" ' doc-reload >body" 1 at-editor 64 current-process copy-to-process
  garbage s" ' doc-signal >body" 1 at-editor 64 current-process copy-to-process
  garbage first-task 512 current-process copy-to-process ;
key-end key-there s" x" keys-there
current constant broken
break-it
discard
\ expect some error
false to closed
T{ broken may-close? -> false }T
run-job
\ expect some error
\ expect: A process could not get ready. Do this again to go on without it.
T{ broken own-host 0<> broken may-close? -> true false }T
run-job
T{ broken own-host -> 0 }T
delete notes

\ A new text needs a name. One that cannot be used, or is taken, leads to another question.
close-all
: loaded ( -- ) 0 0 ['] need-app current-process in-process ;
s" new text" s" taken" write-file
s" Editor" start-application loaded
s" mine" keys-there
cr processes-ready? .
1
1taken
1taken2
\ expect: Save the new file? Then it needs a name.
\ expect: error: the file has no name yet
\ expect: Try again?
\ expect: error: that file exists already
T{ s" taken2" read-file 2dup s" mine|" lines text= -rot free-file unsaved-there? -> true false }T
T{ s" taken" read-file 2dup s" new text" text= -rot free-file -> true }T
delete taken
delete taken2

\ Every file has a window of its own. Opening one again goes back to its text.
close-all
: open-count ( -- n ) editor window-count ;
: name-there? ( text length -- flag ) current >body place-shows count text= ;
s" first" open  s" one" keys-there  current constant with-first
s" second" open  s" two" keys-there  current constant with-second
T{ open-count with-first with-second = -> 2 false }T
T{ s" two" there? -> true }T
s" FIRST" open
T{ current with-first = s" one" there? open-count -> true true 2 }T
\ Each has its own cursor and undo list. The desktop compares the places of their windows, so these differ.
: frame-there ( -- address ) s" editor-frame" 1 at-editor ;
key-undo key-there
T{ s" " there? -> true }T
T{ frame-there with-second show-place frame-there = -> false }T
T{ s" two" there? cursor-there -> true 0 3 }T
T{ with-first >body place-number @ with-second >body place-number @ -> 0 1 }T
\ A file that cannot be opened leaves no empty text behind, and the last one stays current.
s" none|" lines 2dup + 1- 0 swap c! s" zeros" write-file
s" zeros" open
\ expect: error: that is not a text file
T{ open-count current with-second = -> 2 true }T
delete zeros
\ An empty text without a name is used for the next file.
s" Editor" start-application loaded
T{ open-count s" third" open open-count -> 3 3 }T
T{ s" data:third" open open-count -> 3 }T
\ There can be any number of them.
: many-names ( -- ) 12 0 do i n>text open loop ;
many-names
T{ open-count -> 15 }T
\ Ctrl-W goes through all of them, and the Forth window.
: steps ( -- n ) 0 0 window-after begin ?dup while window-after swap 1+ swap repeat ;
T{ steps prompt-program window-count - -> 15 }T
\ The system asks about each one that has changed.
with-first show-place  s" 1" keys-there
cr processes-ready? .
1
2
\ expect: Save the changes in first?
\ expect: Save the changes in second?
T{ s" first" read-file 2dup s" 1|" lines text= -rot free-file s" second" file-exists? -> true false }T

\ A window closes at once if there is nothing to save. Otherwise a question comes first, in the first task.
T{ with-first may-close? job @ -> true 0 }T
with-second show-place
T{ with-second may-close? job @ close-app-word = -> false true }T
cr run-job
3
\ expect: Save the changes in second?
T{ with-second own-host 0<> with-second opened? -> true true }T
with-second may-close? drop cr run-job
1
T{ with-second own-host with-second opened? s" second" file-exists? -> 0 false true }T
\ While a command runs, it cannot ask.
s" third" open  s" 3" keys-there  current constant with-third
: other-job ;
' other-job job !
cr T{ with-third may-close? job @ ' other-job = with-third own-host 0<> -> false true true }T
\ expect: A command is still running.
0 job !

\ Opening and saving with a dialog. At the text prompt, that asks for a name.
close-all
s" pear" s" kept" write-file
: open-job ( -- ) s" open-dialog-here" 0 at-editor run-job ;
: save-as-job ( -- ) s" name-dialog-here" 0 at-editor run-job ;
s" Editor" start-application loaded  cr open-job
1kept
\ expect: Open which file?
T{ s" pear" there? -> true }T
cr open-job
2
\ An error leads to the same question again.
s" none|" lines 2dup + 1- 0 swap c! s" zeros" write-file
cr open-job
1zeros
2
\ expect: error: that is not a text file
\ expect: Try again?
delete zeros
key-end key-there s" s" keys-there
cr save-as-job
1kept
1kept2
\ expect: Save the file under which name?
\ expect: error: that file exists already
T{ s" kept2" name-there? unsaved-there? -> true false }T
T{ s" kept2" read-file 2dup s" pears|" lines text= -rot free-file -> true }T
\ Saving a new text asks for a name as well.
s" Editor" start-application loaded  s" new" keys-there  s" doc-save" 0 at-editor
T{ job @ ' question-job = question-process current-process = -> true true }T
0 job !
\ Not while a command runs
' other-job job !  s" doc-save" 0 at-editor
T{ job @ ' other-job = unsaved-there? -> true true }T
0 job !
close-all
delete kept
delete kept2

\ Keys reach only the text that has the focus.
true canvas  no-window
s" left" open  current constant left  frame-there constant left-frame
s" right" open  current constant right  frame-there constant right-frame
: draw-both ( -- ) begin-hosts right own-host show-host  left own-host show-host ;
: settled ( -- ) left window-process wait-for-process right window-process wait-for-process ;
: both-frames ( -- ) draw-both settled draw-both settled ;
left-frame to focus  char l to ui-key begin-hosts settled right own-host show-host left own-host show-host 0 to ui-key no-window
right-frame to focus  char r to ui-key begin-hosts settled left own-host show-host right own-host show-host 0 to ui-key
T{ right show-place s" r" there? left show-place s" l" there? -> true true }T
\ Ctrl-C copies there.
T{ left-frame to focus key-copies? 0 to focus key-copies? -> true false }T

\ Dragging moves only one window, by as much as the mouse. The process has the place.
: left-x ( -- x ) left-frame left window-process get-value ;
: mouse-frame ( -- ) left-frame dup to top-window to press-window  begin-hosts settled left own-host show-host right own-host show-host ;
left-x
left-x 100 + dup to mouse-x to press-x
left-frame 8 + left window-process get-value 10 + dup to mouse-y to press-y
true to mouse-pressed true to mouse-down mouse-frame
false to mouse-pressed  -40 +to mouse-x  mouse-frame
T{ dup left-x - -> 40 }T
drop false to mouse-down mouse-frame
no-window false canvas page
close-all
delete first
delete windows.txt
delete second
0 to focus

\ The text area follows the size of the window, and the cursor stays visible.
look-inside ed-init
: many-lines ( -- ) 60 0 do i n>text ed-insert s" |" lines ed-insert loop ;
many-lines
: size-editor { columns rows -- }
  columns ed-margin + text-width 56 + editor-frame window-width !  rows line-height * text-y + 72 + editor-frame window-height !
  60 editor-frame window-y !  20 editor-frame window-x !  fit-editor ;
T{ 70 25 size-editor ed-columns ed-rows cursor-line ed-top @ - -> 70 25 24 }T
T{ 50 12 size-editor ed-columns ed-rows cursor-line ed-top @ - -> 50 12 11 }T
\ A line that does not fit continues in the next row, after a blank if there is one. The cursor moves by rows.
: rows? ( -- starts... ) text-rows 0 ?do i nth-row row-start @ loop ;
: long-line ( -- ) 12 0 do s" four " ed-insert loop s" |" lines ed-insert s" end" ed-insert set-goal ;
ed-init 50 12 size-editor long-line
T{ rows? text-rows 1 line-begins? 2 line-begins? -> 0 50 61 3 false true }T
T{ cursor-row row-column cursor-line cursor-column -> 2 3 1 3 }T
key-up ed-key
T{ ed-cursor cursor-row row-column cursor-line cursor-column cursor-place s" 1:54" text= -> 53 1 3 0 53 true }T
key-up ed-key
T{ ed-cursor cursor-row -> 3 0 }T
key-end ed-key
T{ ed-cursor cursor-row -> 60 1 }T
\ A word that is too long is divided, also after blanks. A blank that would be the first character outside stays in its row.
: letters ( n -- ) 0 ?do [char] x ed-type loop ;
ed-init s"     " ed-insert 120 letters
T{ rows? -> 0 50 100 }T
ed-init 50 letters s"  ab" ed-insert
T{ rows? row-column 0 row-end -> 0 51 2 50 }T
ed-init 50 letters bl ed-type
T{ rows? 0 row-end -> 0 51 }T
\ The start of a row is right after any change, also after one that is taken back.
ed-init 60 letters
T{ text-rows key-undo ed-key text-rows key-redo ed-key text-rows -> 2 1 2 }T
\ With another width, the same text stays at the top.
: paragraphs ( -- ) 40 0 do long-line s" |" lines ed-insert loop ;
ed-init paragraphs 50 12 size-editor  ed-length 2/ to ed-cursor show-cursor
: top-text ( -- position ) ed-top @ nth-row row-start @ ;
top-text 70 12 size-editor ed-cursor swap to ed-cursor cursor-row ed-top @ - swap to ed-cursor constant moved-by
T{ moved-by 0 12 within  cursor-row ed-top @ - 0 12 within -> true true }T
\ The margin has room for the largest number.
: thousand-lines ( -- ) 1000 0 do key-enter ed-type loop ;
T{ ed-margin thousand-lines fit-editor ed-margin -> 4 5 }T
ed-init many-lines fit-editor
\ More room at the end of the text shows earlier lines.
T{ 64 22 size-editor ed-columns ed-rows ed-top @ -> 64 22 39 }T
T{ 1 1 size-editor editor-frame window-width @ editor-frame window-height @ -> 480 260 }T
64 22 size-editor  ed-init
