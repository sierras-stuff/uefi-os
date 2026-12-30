\ The editor. ED-KEY gets the keys, so that no window is needed.
new
look-inside
\ Here its words run in the kernel, so that the tests can use its variables.
false to ed-separate  ed-init
: ed-evaluate fetch-text ed-evaluate ;
: show-error error-offset show-error ;
: keys over + swap ?do i c@ ed-key loop ;

\ Typing and deleting. The text is what was typed, without the gap that the editor
\ keeps at the cursor.
s" notes" ed-open
s" : two" keys key-enter ed-key s" 2 ;" keys
T{ ed-lines ed-cursor ed-changed -> 2 9 true }T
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
T{ ed-status count s" there is nothing to redo" text= changes-done changes-made = -> true true }T
\ Back to the beginning
: undo-all begin changes-done while key-undo ed-key repeat ;
undo-all
T{ ed-length ed-cursor -> 0 0 }T
key-undo ed-key
T{ ed-status count s" there is nothing to undo" text= -> true }T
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
T{ there-and-back ed-length ed-size <= -> true true }T

\ When the list of changes is full, the oldest are dropped and the rest still works.
\ Each round makes two steps, so this fills it more than once.
: fill-list 20000 0 do [char] a ed-type end-step key-backspace ed-key loop ;
fill-list
T{ changes-done max-changes <= changes-done max-changes 2/ >= there-and-back -> true true true }T
\ The same with long pieces of text, which fill the space for the characters.
: all 0 to ed-mark ed-length to ed-cursor ;
: to-end ed-length to ed-cursor select-none ;
: double to-end all key-copy ed-key to-end key-paste ed-key ;
s" 12345678|" lines ed-text swap move 9 to ed-length forget-changes to-end
: grow begin ed-length 2* ed-size <= while double repeat ; grow
T{ ed-length -> 73728 }T
all key-copy ed-key to-end
: replace-all 12 0 do all key-paste ed-key loop ; replace-all
T{ changes-done 2 > changed-text-end max-changed-text <= there-and-back -> true true true }T

\ What does not fit is not pasted, and the selection stays.
all key-copy ed-key to-end key-left shift key-paste ed-key
T{ ed-status count s" the text is too long" text= ed-length ed-size <= selected? -> true true true }T
to-end

\ The Forth window pastes the same text, as one line.
30 field: line
s" one|two" lines clip!  line to field  key-paste edit-field
T{ line field-text s" one two" text= -> true }T

\ Opening another file forgets the changes, but opening the same one does not.
s" : two|2 ;" lines ed-text swap move 9 to ed-length forget-changes to-end

\ Another file cannot replace unsaved text. After saving, the text can be run.
s" other" ed-open
\ expect: error: the editor has unsaved changes; save or discard them
ed-store
T{ ed-changed s" notes" read-file 2dup + 1- c@ -rot free-file -> false 10 }T
T{ ed-evaluate two -> 2 }T
char x ed-key ed-store s" notes" ed-open
T{ changes-done 0> -> true }T
key-undo ed-key ed-store

\ Neither the editor nor SAVE may overwrite what the other wrote.
new
load notes
look-inside
key-end ed-key char ! ed-key ed-store
: three 3 ;
save
\ expect: error: that file was changed elsewhere; use another name
save notes2
char ! ed-key
s" from elsewhere" s" notes" write-file
ed-store
\ expect: error: the file was changed elsewhere; try edit-as
discard
T{ ed-text ed-length s" from elsewhere" text= ed-changed -> true false }T

\ An error moves the cursor to its place in the text.
key-end ed-key key-enter ed-key s" 1 drop missing 2" keys
ed-evaluate
\ expect: error: from is not defined
show-error
T{ cursor-line cursor-column -> 0 4 }T
\ The same behind a line with an empty comment
s" \|missing3 2" lines ed-text swap move 12 to ed-length
ed-evaluate
\ expect: error: missing3 is not defined
show-error
T{ cursor-line cursor-column -> 1 8 }T

\ When the system stops, only a text that has changed matters, and not an empty new one.
T{ ed-unsaved? discard ed-unsaved? -> true false }T

\ Without a file, the text can be typed first. EDIT-AS gives it a name.
0 ed-name c!
discard
T{ ed-length ed-changed -> 0 false }T
s" text" keys ed-store
\ expect: error: it has no name yet; use edit-as
edit-as notes3
ed-store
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
T{ find-next selection ed-status count s" went on from the start" text= -> 0 4 true }T
T{ find-previous selection ed-status count s" went on from the end" text= -> 16 20 true }T
T{ find-previous selection ed-status c@ -> 11 15 0 }T
s" plum" find:
T{ find-next selection ed-status count s" not found" text= -> 11 15 true }T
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
T{ key-escape find-key focus ed-text = -> true true }T
0 to ed-mark 3 to ed-cursor  key-find ed-key
T{ sought s" pet" text= -> true }T
key-enter find-key drop  key-find-next ed-key  key-find ed-key  s" r" in-field
T{ sought s" r" text= selection -> true 7 8 }T
\ It does not take several lines.
s" one|two" lines dup to ed-length ed-text swap move  0 to ed-mark ed-length to ed-cursor  key-find ed-key
T{ sought s" r" text= -> true }T
ed-text to focus  0 to ed-length at-start  forget-changes  false to ed-changed

\ From here on, the editor is in its process, as it is for users. The variables here are not
\ those that it uses.
true to ed-separate  0 to ed-length
: do-there ( xt -- ) 0 0 rot in-editor ;
: key-there ( key -- ) 1 0 ['] ed-key in-editor ;
: keys-there ( text length -- ) over + swap ?do i c@ key-there loop ;
: there? ( text length -- flag ) 0 2 ['] ed-contents in-editor ed-fetch 2dup >r >r text= r> r> free-file ;
: cursor-there ( -- line column ) 0 1 ['] cursor-line in-editor  0 1 ['] cursor-column in-editor ;
: unsaved-there? ( -- flag ) 0 1 ['] ed-unsaved? in-editor ;
s" : six 6 ;" s" notes" write-file
s" notes" open-text
T{ s" : six 6 ;" there? ed-length unsaved-there? -> true 0 false }T
key-end key-there s"  six" keys-there
T{ s" : six 6 ; six" there? unsaved-there? -> true true }T
\ An error there is one here.
s" other" open-text
\ expect: error: the editor has unsaved changes; save or discard them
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

\ Finding works there as well.
s" SIX" find-field set-field
find-field dup 3 cells 6 + editor copy-to-process
' find-next do-there
T{ cursor-there -> 0 5 }T
' find-next do-there
T{ cursor-there -> 0 13 }T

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

\ A text as long as it can be, there and back
here ed-size allot  dup ed-size char z fill  dup ed-size s" large" write-file  drop
s" large" open-text
T{ 0 2 ' ed-contents in-editor ed-fetch 2dup checksum -rot tuck free-file -> here ed-size - ed-size checksum ed-size }T
0 ed-size - allot
discard
delete large
delete notes

\ If its process is destroyed, everything else goes on, and DISCARD brings the editor back
\ with a new one.
create garbage 512 allot  garbage 512 $ff fill
garbage ' ed-reload >body 64 editor copy-to-process
garbage first-task 512 editor copy-to-process
discard
\ expect some error
T{ ed-process -> 0 }T
s" x" keys-there
T{ s" x" there? -> true }T
discard
T{ s" " there? unsaved-there? -> true false }T

\ A new text needs a name. One that cannot be used, or is taken, leads to another question.
s" new text" s" taken" write-file
s" mine" keys-there
cr processes-ready? .
1
1taken
1taken2
\ expect: Save the new text? Then it needs a name.
\ expect: error: it has no name yet; use edit-as
\ expect: Try again?
\ expect: error: that file exists already
T{ s" taken2" read-file 2dup s" mine|" lines text= -rot free-file unsaved-there? -> true false }T
T{ s" taken" read-file 2dup s" new text" text= -rot free-file -> true }T
discard
delete taken
delete taken2
