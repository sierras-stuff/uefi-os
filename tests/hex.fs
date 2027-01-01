\ The hex editor. Its words run here in the kernel, so that the tests can use its variables. The end is about the
\ process that a window really has.
new
include applications/hex/main.fs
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
\ A copy under another name
s" name-dialog-here" 0 at-hex
: run-job ( -- ) job @ 0 job ! execute ;
cr run-job
1second-sample
\ expect: Save it under which name?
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
