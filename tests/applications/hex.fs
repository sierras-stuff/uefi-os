\ The hex editor. Its words run here in the kernel, so that the tests can use its variables. The end is about the
\ process that a window really has.
new
include applications/files/hex/main.fs
default-words
hex-words internals current-wordlist forth constant hex-list
: look-at-hex definition-changes @ look-inside hex-list enter-wordlist definition-changes ! ;
look-at-hex
hx-init
: status? ( text length -- flag ) doc-status count text= ;
: keys ( text length -- ) bounds ?do i c@ hx-key loop ;

\ Without a file, there are no bytes, and keys do nothing.
s" 4d" keys key-down hx-key key-page-down hx-key key-undo hx-key
T{ hx-cursor hx-length doc-changed s" there is nothing to undo" status? -> 0 0 false true }T
\ It changes files but does not begin any.
s" no-such-file" doc-open
\ expect: error: there is no file of that name
T{ s" no-such-file" file-exists? doc-name c@ -> false 0 }T

\ A file with all bytes from 0 to 255, and 1000 in all
create sample 1000 allot  : fill-sample 1000 0 do i sample i + c! loop ; fill-sample
sample 1000 s" sample" write-file
s" sample" doc-open
: same-as-sample? ( -- flag ) hx-length 1000 = if true 1000 0 do i hx-at c@ i 255 and = and loop else false then ;
T{ same-as-sample? hx-lines hx-cursor doc-changed -> true 63 0 false }T

\ Moving. The arrows and pages stay in the column, and nothing leaves the file.
: at-byte ( offset key -- offset ) swap go-to-byte hx-key hx-cursor ;
T{ 5 key-right at-byte 5 key-left at-byte 5 key-down at-byte 37 key-up at-byte -> 6 4 21 21 }T
T{ 0 key-left at-byte 3 key-up at-byte 999 key-right at-byte 990 key-down at-byte -> 0 3 999 990 }T
T{ 21 key-home at-byte 21 key-end at-byte 995 key-end at-byte -> 16 31 999 }T
T{ 5 key-page-down at-byte 941 key-page-down at-byte 341 key-page-up at-byte 37 key-page-up at-byte -> 341 989 5 5 }T
\ The last row has 8 bytes, so a column behind them ends in the row above.
T{ 973 key-page-down at-byte -> 989 }T
\ The cursor stays visible.
: visible? ( -- flag ) hx-cursor 16 / hx-top @ dup hx-rows + within ;
T{ 999 go-to-byte visible? hx-top @ 0 go-to-byte visible? hx-top @ -> true 41 true 0 }T
T{ 1000 scroll-bytes hx-top @ -1000 scroll-bytes hx-top @ -> 41 0 }T

\ Two digits change a byte, and then the next one is at the cursor.
16 go-to-byte s" 4" keys
T{ 16 hx-at c@ hx-cursor hx-second? doc-changed -> $40 16 true true }T
s" D5a" keys
T{ 16 hx-at c@ 17 hx-at c@ hx-cursor hx-second? edits-done -> $4d $5a 18 false 2 }T
\ Other characters than digits do nothing there. Moving forgets the first digit.
s" xg " keys
T{ hx-cursor edits-done -> 18 2 }T
s" f" keys key-right hx-key key-left hx-key s" e" keys
T{ 18 hx-at c@ hx-cursor hx-second? -> $e2 18 true }T
\ Each byte is one step for undo, and the cursor goes there.
100 go-to-byte key-undo hx-key
T{ 18 hx-at c@ hx-cursor -> $f2 18 }T
key-undo hx-key key-undo hx-key key-undo hx-key
T{ same-as-sample? hx-cursor edits-done -> true 16 0 }T
key-redo hx-key key-redo hx-key
T{ 16 hx-at c@ 17 hx-at c@ 18 hx-at c@ -> $4d $5a 18 }T
\ A digit after undo begins a new change, and then there is nothing to repeat.
key-undo hx-key s" 77" keys key-redo hx-key
T{ 17 hx-at c@ edits-done edits-made s" there is nothing to redo" status? -> $77 2 2 true }T
\ The same byte again is no change, also if only its first digit is the same.
32 go-to-byte s" 20" keys s" 2f" keys
T{ hx-cursor edits-done 33 hx-at c@ -> 34 3 $2f }T
\ The last byte can be changed, and nothing comes after it.
999 go-to-byte s" 1234" keys
T{ hx-cursor 999 hx-at c@ hx-length -> 999 $34 1000 }T

\ On the side of the characters, typing changes these.
64 go-to-byte key-tab hx-key s" Hi 4d" keys
T{ hx-text? 64 hx-at 5 s" Hi 4d" text= hx-cursor -> true true 69 }T
key-tab hx-key
T{ hx-text? -> false }T

\ Saving, also between the two digits of a byte: then the second one is a new difference from the file.
80 go-to-byte s" a" keys doc-save
T{ doc-changed s" saved" status? -> false true }T
s" b" keys
T{ doc-changed 80 hx-at c@ -> true $ab }T
doc-save
: in-file? ( byte offset -- flag ) s" sample" read-file { byte offset text size } text offset + c@ byte =  size 1000 = and  text size free-file ;
T{ $ab 80 in-file? $34 999 in-file? char H 64 in-file? -> true true true }T
\ Undo goes on after saving, and that is a change, too.
key-undo hx-key
T{ 80 hx-at c@ doc-changed -> $50 true }T
\ A file that something else has changed is not overwritten, and the changes can be given up.
sample 1000 s" sample" write-file
doc-save
\ expect: error: the file was changed elsewhere; save it under another name
doc-reload
T{ same-as-sample? doc-changed edits-done hx-cursor -> true false 0 80 }T

\ The numbers at the cursor, with the lowest byte first. They must not go over the end of the file.
16 go-to-byte
T{ 1 value-here 2 value-here 4 value-here 8 value-here -> $10 $1110 $13121110 $1716151413121110 }T
T{ 993 go-to-byte 8 value-fits? 4 value-fits? 992 go-to-byte 8 value-fits? -> false true true }T
T{ 998 go-to-byte describe-values s" 8 bits: 230  16: 59366  32: -  64: -" text= -> true }T
T{ -1 unsigned-text s" 18446744073709551615" text= 0 unsigned-text s" 0" text= -> true true }T
T{ 26 go-to-byte describe-place s" Offset 0000001a = 26 of 1000" text= -> true }T

\ Finding numbers. Blanks do not matter, and every search goes on at the other end.
: numbers ( text length -- ) false find-text ! pattern-field set-field ;
: texts   ( text length -- ) true find-text ! pattern-field set-field ;
: next ( -- offset ) find-next hx-cursor ;
: previous ( -- offset ) find-previous hx-cursor ;
0 go-to-byte s" 10 11 12" numbers
T{ next hx-found next next next -> 16 3 272 528 784 }T
T{ next s" went on from the start" status? -> 16 true }T
T{ previous s" went on from the end" status? previous doc-status c@ -> 784 true 528 0 }T
s" e6E7" numbers
T{ next previous -> 742 486 }T
s" ff00" numbers
T{ 0 go-to-byte next next next next -> 255 511 767 255 }T
\ At the cursor itself, and at the very end
255 go-to-byte
T{ next -> 255 }T
s" e5 e6 e7" numbers
T{ 990 go-to-byte next previous -> 997 741 }T
s" 11 10" numbers
T{ next s" not found" status? previous s" not found" status? -> 741 true 741 true }T
\ What cannot be looked for
s" 1" numbers find-next
\ expect: error: type two hexadecimal digits for each byte
s" 12 zz" numbers find-next
\ expect: error: type two hexadecimal digits for each byte
s"  " numbers find-previous
\ expect: error: there is nothing to look for
\ Texts have capital and small letters. The longest one fills the field.
s" abc" texts
T{ 0 go-to-byte next s" ABC" texts next -> 97 321 }T
sample 32 + 60 texts
T{ next hx-found -> 544 60 }T
\ A search of a large file looks at each place where the first byte fits.
: one-in-many ( n -- ) dup hx-memory need-memory over erase to hx-length  0 go-to-byte ;
300000 one-in-many  1 299999 hx-at c!  s" 00 01" numbers
T{ next previous -> 299998 299998 }T
doc-reload

\ Selecting. With Shift, keys select from the byte where that began, in both directions, and that byte belongs to it.
: shift ( key -- ) key-shift + hx-key ;
T{ 40 go-to-byte selected? selection -> false 40 1 }T
key-right shift key-right shift
T{ selection selected? hx-cursor -> 40 3 true 42 }T
key-up shift
T{ selection hx-cursor -> 26 15 26 }T
key-end shift
T{ selection -> 31 10 }T
key-right hx-key
T{ selected? hx-cursor -> false 32 }T
T{ 0 go-to-byte select-all selection hx-top @ -> 0 1000 0 }T
\ At the end of the file there is no more to select. Typing changes the byte at the cursor, and nothing else.
998 go-to-byte key-down shift key-right shift key-right shift
T{ selection -> 998 2 }T
40 go-to-byte key-right shift s" 77" keys
T{ 40 hx-at c@ 41 hx-at c@ selected? edits-done -> 40 $77 false 1 }T
key-undo hx-key
\ From a match, selecting goes on at its end.
s" 20 21 22" numbers 0 go-to-byte find-next key-right shift
T{ selection -> 32 4 }T

\ Copying as numbers, 16 in a line, and without a selection the byte at the cursor. Pasting writes over as many bytes, and selects them.
: clip? ( text length -- flag ) clipboard clip-length text= ;
200 go-to-byte key-copy hx-key
T{ s" c8" clip? s" copied 1 byte" status? -> true true }T
77 go-to-byte key-right shift key-right shift key-copy hx-key
T{ s" 4d 4e 4f" clip? s" copied 3 bytes" status? -> true true }T
300 go-to-byte key-paste hx-key
T{ 300 hx-at 3 s" MNO" text= hx-cursor selection edits-done doc-changed -> true 300 300 3 3 true }T
\ That is one step, and redo goes there again.
0 go-to-byte key-undo hx-key
T{ same-as-sample? hx-cursor edits-done -> true 300 0 }T
0 go-to-byte key-redo hx-key
T{ 300 hx-at 3 s" MNO" text= hx-cursor edits-done -> true 300 3 }T
\ Two pastes are two steps.
key-right hx-key key-paste hx-key key-undo hx-key
T{ 300 hx-at 3 s" MNO" text= edits-done -> true 3 }T
key-undo hx-key
\ The same bytes again change nothing, and a part that is the same does not divide the step.
doc-reload  77 go-to-byte key-paste hx-key
T{ edits-done doc-changed selection -> 0 false 77 3 }T
s" 64 ff 66" clip!  100 go-to-byte key-paste hx-key  s" ff 65 ff" clip!  100 go-to-byte key-paste hx-key
T{ edits-done key-undo hx-key edits-done key-undo hx-key edits-done same-as-sample? -> 4 1 0 true }T
\ More than a line, there and back
32 go-to-byte key-down shift key-down shift key-copy hx-key
T{ clip-length clipboard 47 + c@ clipboard 97 + c@ -> 98 10 char 0 }T
500 go-to-byte key-paste hx-key
: same-bytes? ( offset offset length -- flag ) { one other size } true size 0 do one i + hx-at c@ other i + hx-at c@ = and loop ;
T{ 32 500 33 same-bytes? 533 hx-at c@ -> true 533 255 and }T
key-undo hx-key
\ Everything, in one step
select-all key-copy hx-key  hx-bytes 1000 erase  0 go-to-byte key-paste hx-key
T{ clip-length same-as-sample? edits-done -> 2999 true 996 }T
key-undo hx-key
: all-zero? hx-bytes 1000 0 count-char 1000 = ;
T{ edits-done all-zero? -> 0 true }T
doc-reload
\ It pastes from the start of the selection, in whatever order that was made, and other ways to write numbers are fine.
: lines ( text length -- text length ) 2dup bounds ?do i c@ [char] | = if 10 i c! then loop ;
s" 0A0b|  0C" lines clip!
52 go-to-byte key-left shift key-left shift key-paste hx-key
T{ 50 hx-at c@ 51 hx-at c@ 52 hx-at c@ 53 hx-at c@ -> 10 11 12 53 }T
key-undo hx-key
\ What does not fit, or is no number, changes nothing.
s" 01 02 03" clip!  998 go-to-byte key-paste hx-key
\ expect: error: that is too long for the rest of the file
s" 01 2" clip!  0 go-to-byte key-paste hx-key
\ expect: error: the clipboard has no hexadecimal numbers
s" hello" clip!  key-paste hx-key
\ expect: error: the clipboard has no hexadecimal numbers
s" " clip!  key-paste hx-key
\ expect: error: the clipboard is empty
T{ edits-done same-as-sample? -> 0 true }T
\ On the other side, the clipboard has the characters themselves.
key-tab hx-key  65 go-to-byte key-right shift key-right shift key-copy hx-key
T{ s" ABC" clip? -> true }T
s" 4d 5a" clip!  10 go-to-byte key-paste hx-key
T{ 10 hx-at 5 s" 4d 5a" text= selection -> true 10 5 }T
key-undo hx-key
\ A text has no zeros, so these can only be copied as numbers.
255 go-to-byte key-right shift key-copy hx-key
\ expect: error: these bytes are no text; copy them as numbers
key-tab hx-key  255 go-to-byte key-right shift key-copy hx-key
T{ s" ff 00" clip? same-as-sample? -> true true }T
\ A large selection
200000 one-in-many  select-all key-copy hx-key
T{ clip-length -> 599999 }T
7 199999 hx-at c!  0 go-to-byte key-paste hx-key
T{ 199999 hx-at c@ edits-done selection -> 0 1 0 200000 }T
\ Without a file
0 to hx-length 0 go-to-byte  select-all key-right shift  key-copy hx-key
\ expect: error: there is nothing to copy
T{ selected? -> false }T
false to doc-changed doc-reload

\ Offsets are hexadecimal, or decimal with #.
: offset ( text length -- offset ) offset-field set-field try-offset hx-cursor ;
T{ s" 1a4" offset s" #100" offset s" $3E7" offset s" 0" offset -> 420 100 999 0 }T
T{ s" 3e8" offset -> 0 }T
\ expect: error: the file has no such byte
T{ s" -1" offset s" xyz" offset s" " offset base @ -> 0 0 0 10 }T
\ expect: error: the file has no such byte
\ expect: error: that is no number
\ expect: error: that is no number

\ The window with the mouse. A click goes to a byte, on the side where it is.
true canvas
: mouse! ( x y -- ) 2dup to press-y to press-x to mouse-y to mouse-x ;
: draw-on ( pressed? released? window -- )
  dup to top-window to press-window  to mouse-released to mouse-pressed
  draw-hex  false to mouse-pressed false to mouse-released ;
: in-window ( x y -- ) hex-frame window-y @ + title-height + swap hex-frame window-x @ + swap mouse! ;
: click-at ( x y -- ) in-window true false hex-frame draw-on ;
: row-middle ( row -- y ) row-y 10 + ;
3 byte-x 8 + 2 row-middle click-at
T{ hx-cursor hx-text? focus hex-frame = -> 35 false true }T
: clicked ( x row -- offset ) row-middle click-at hx-cursor ;
T{ 7 byte-x 30 + 0 clicked 8 byte-x 2 + 0 clicked 15 byte-x 30 + 0 clicked -> 7 8 15 }T
15 char-x 8 + 1 row-middle click-at
T{ hx-cursor hx-text? -> 31 true }T
0 char-x 8 + 1 row-middle click-at
T{ hx-cursor -> 16 }T
20 21 row-middle click-at
T{ hx-cursor hx-text? -> 336 false }T
\ Dragging selects, on the side where it began, and scrolls behind the last row.
: drag-to ( x y -- ) \ PRESS-X and PRESS-Y stay.
  press-x press-y 2swap in-window to press-y to press-x  true to mouse-down  false false hex-frame draw-on  false to mouse-down ;
3 byte-x 8 + 2 row-middle click-at  6 byte-x 8 + 3 row-middle drag-to
T{ selection hx-text? -> 35 20 false }T
1 byte-x 8 + 2 row-middle drag-to
T{ selection -> 33 3 }T
15 char-x 8 + 2 row-middle drag-to
T{ selection hx-text? -> 35 13 false }T
3 char-x 8 + 2 row-middle click-at  2 char-x 8 + 1 row-middle drag-to
T{ selection hx-text? -> 18 18 true }T
2 char-x 8 + 24 row-middle drag-to
T{ hx-top @ hx-cursor selection drop -> 3 386 35 }T
T{ describe-place s" Offset 00000182 = 386 of 1000, selected: 352" text= -> true }T
key-tab hx-key 0 go-to-byte 20 21 row-middle click-at
\ The wheel scrolls without moving the cursor.
: turn ( n -- ) to wheel  hex-frame to top-window  0 0 hex-frame draw-on  0 to wheel ;
T{ 2 turn hx-top @ hx-cursor -5 turn hx-top @ -> 6 336 0 }T

\ Keys go to the bytes, or to the field of a dialog that has the focus. Esc closes that.
: type-in ( key -- ) to ui-key 0 0 hex-frame draw-on 0 to ui-key ;
: type-text ( text length -- ) bounds ?do i c@ type-in loop ;
0 go-to-byte s" " pattern-field set-field  false find-text !
key-find type-in
T{ focus pattern-field = hx-dialog 0<> -> true true }T
s" 20 21" type-text key-enter type-in
T{ hx-cursor edits-done pattern-field field-text s" 20 21" text= -> 32 0 true }T
key-find-next type-in
T{ hx-cursor -> 288 }T
key-escape type-in
T{ hx-dialog focus hex-frame = -> 0 true }T
key-offset type-in s" 40" type-text key-enter type-in
T{ hx-cursor hx-dialog focus hex-frame = -> 64 0 true }T
s" ff" type-text
T{ 64 hx-at c@ doc-changed title-text s" Hex editor: sample (changed)" text= -> 255 true true }T
key-undo type-in
\ The menus
: item-in ( x n -- )
  over 14 in-window true false hex-frame draw-on  false true hex-frame draw-on
  24 * bar-height + 12 + in-window  false true hex-frame 1+ draw-on ;
14 text-width constant in-go
T{ in-go 5 item-in hx-cursor in-go 4 item-in hx-cursor -> 999 0 }T
no-window  0 to focus  false canvas page

\ In their processes, each file has a window, which the command opens. Files that are no text can be opened, too.
s" Hex editor" check-application entry-word @ constant program
: current ( -- window ) program last-window ;
: current-process ( -- process ) current window-process ;
create order 200 allot
: at-hex { text length out -- j*x }
  s" hex-words internals document-words internals " order place-text  text length order append-text
  order count current-process mail  2 out ['] evaluate current-process in-process ;
: open ( name length -- ) s" Hex editor" open-with ;
\ The command would go to the desktop, whose new window then gets what is typed here.
true in-desktop ! hex-edit sample  false in-desktop !
T{ program window-count s" hx-length hx-cursor" 2 at-hex s" sample" program window-showing current = -> 1 1000 0 true }T
s" data:sample" open
T{ program window-count -> 1 }T
s" missing" open
\ expect: error: there is no file of that name
T{ program window-count -> 1 }T
s" 16 go-to-byte  char f hx-key char f hx-key" 0 at-hex
\ The system asks before it stops. 1 is Save.
cr processes-ready? .
1
\ expect: Save the changes in sample?
T{ 255 16 in-file? s" doc-unsaved?" 1 at-hex -> true false }T
\ The clipboard is that of all applications, also for the field of a dialog.
s" 00 17 2A" clip!  s" 32 go-to-byte paste-bytes" 0 at-hex
T{ s" 34 hx-at c@" 1 at-hex -> 42 }T
s" 48 go-to-byte 49 select-to copy-bytes" 0 at-hex
T{ clipboard clip-length s" 30 31" text= -> true }T
s" ui-words internals pattern-field to field key-paste edit-field find-next" 0 at-hex
T{ s" hx-cursor hx-found" 2 at-hex -> 304 2 }T
s" take-back" 0 at-hex
\ A copy under another name
s" name-dialog-here" 0 at-hex
: run-job ( -- ) job @ 0 job ! execute ;
cr run-job
1second-sample
\ expect: Save the file under which name?
T{ s" second-sample" read-file tuck free-file s" second-sample" program window-showing 0<> -> 1000 true }T
\ An empty file has no bytes, and its window can be drawn.
s" " s" empty" write-file
s" empty" open
T{ program window-count s" hx-length" 1 at-hex -> 2 0 }T
: close-all ( -- ) place-room 0 do i nth-place program window-of? if i nth-place close-window then loop ;
close-all
\ The one without a file is used for the next one.
s" Hex editor" start-application  0 0 ' need-app current-process in-process
s" sample" open
T{ program window-count -> 1 }T
close-all
delete sample
delete second-sample
delete empty
0 to focus

\ The height of the window decides how many rows there are. The width stays the same.
look-inside
: size-hex ( rows -- )
  line-height * rows-y + 110 + hex-frame window-height !  60 hex-frame window-y !  fit-hex ;
hex-frame window-width @
T{ 30 size-hex hx-rows -> 30 }T
T{ 12 size-hex hx-rows over hex-frame window-width @ = -> 12 true }T
drop 22 size-hex
