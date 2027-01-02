\ The file explorer. The words behind its keys and buttons run here in the kernel, and so does the window
\ at first, with a simulated mouse. The end is about the process that it really has. The FAT disks are
\ those of fat.fs.
new
include applications/files/files/main.fs
default-words
explorer-words internals current-wordlist forth constant explorer-list
: look-at-explorer definition-changes @ look-inside explorer-list enter-wordlist definition-changes ! ;
look-at-explorer
first-process @ constant before

allow-writing 2:

\ The main disk, which is the data disk. The list goes by the names, and folders come first.
s" x" s" pear" write-file  s" xyz" s" Apple" write-file  s" " s" fig" write-file
: shown? ( title length n -- flag ) fx-entry fx-name text= ;
: shows ( title length -- n ) \ its place in the list, or -1
  fx-count 0 ?do 2dup i shown? if 2drop i unloop exit then loop 2drop -1 ;
s" " go-to
T{ s" apple" shows s" fig" shows < s" fig" shows s" pear" shows < -> true true }T
T{ s" apple" shows fx-entry dup fx-size swap fx-folder? -> 3 false }T
s" 2:" go-to
T{ s" CIRCLE" 0 shown? s" DOCS" 1 shown? s" Many files" 2 shown? s" BIG.BIN" shows s" kind.txt" shows < -> true true true true }T
: ordered? ( -- flag ) true fx-count 1 ?do i fx-entry i 1- fx-entry entry-before? 0= and loop ;
s" 3:many files" go-to
T{ fx-count ordered? -> 150 true }T

\ Going down into folders and up again, to the list of the disks and to the main one
s" 3:" go-to
: choose ( name length -- ) shows fx-select ;
: path? ( text length -- flag ) fx-path count text= ;
: enter-key key-enter fx-key  false to fx-open-next ['] (open) try ;    \ as the window does it
s" docs" choose  enter-key
s" letters" choose  enter-key
T{ s" 3:docs/letters" path? s" first.txt" shows -> true 0 }T
key-backspace fx-key
T{ s" 3:docs" path? -> true }T
key-backspace fx-key key-backspace fx-key key-backspace fx-key
T{ fx-disks? s" shared" shows 0> s" sixteen" shows 0> -> true true true }T
s" sixteen" choose  enter-key
T{ s" sixteen:" path? s" kind.txt" shows 0> -> true true }T
go-to-disks s" data" choose enter-key
T{ fx-path c@ fx-disks? s" pear" shows 0< -> 0 false false }T
s" shared:docs" go-to
T{ s" shared:docs" path? s" read me.txt" shows 0< fx-title s" Files: shared:docs" text= -> true false true }T
key-backspace fx-key
T{ s" shared:" path? fx-disks? -> true false }T

\ The keys that move stop at both ends, and what is selected stays visible.
s" 2:many files" go-to
: visible? ( -- flag ) fx-selected fx-top @ dup fx-rows + within ;
key-up fx-key
T{ fx-selected visible? -> 0 true }T
key-page-down fx-key key-down fx-key
T{ fx-selected fx-top @ visible? -> 17 2 true }T
key-end fx-key key-down fx-key
T{ fx-selected visible? -> 149 true }T
key-home fx-key
T{ fx-selected fx-top @ -> 0 0 }T

\ Copying a file to the main disk, which works once
: status? ( text length -- flag ) fx-status count text= ;
s" 2:" go-to  s" kind.txt" choose
' (copy) try
T{ s" copied to data:" status? s" kind.txt" file-exists? -> true true }T
' (copy) try
\ expect: error: that file exists already
s" docs" choose ' (copy) try
\ expect: error: that is a folder

\ From there, a file goes to the folder that was shown last on another disk that can change.
s" 2:docs" go-to  s" 1:efi/boot" go-to  ' (delete) try
\ expect: error: that disk can only be read; see allow-writing
s" " go-to s" pear" choose ' (copy) try
T{ s" copied to 2:docs/" status? s" 2:docs/pear" file-exists? -> true true }T
0 fx-other c!  s" fig" choose ' (copy) try
T{ fx-other c@ 0> -> true }T
fx-other count s" fig" choose chosen-file 2swap in-folder delete-file
s" 2:docs" go-to s" pear" choose ' (delete) try
T{ s" 2:docs/pear" file-exists? -> true }T
' (delete) try
T{ s" 2:docs/pear" file-exists? s" pear" shows -> false -1 }T

\ The list follows what happens to the files. Deleting needs a second step.
s" " go-to
s" kind.txt" choose
' (delete) try
T{ fx-sure s" kind.txt" file-exists? -> true true }T
key-up fx-key
T{ fx-sure -> false }T
s" kind.txt" choose ' (delete) try ' (delete) try
T{ s" kind.txt" file-exists? s" kind.txt" shows fx-sure -> false -1 false }T
T{ disk-changes fx-changes = s" x" s" plum" write-file disk-changes fx-changes = -> true false }T

\ A query shows the files of the data disk that fit, by their names. The list follows the disk here, too.
set pear colour=green taste=sweet
set apple colour=green
set fig colour=blue
s" 2:docs" go-to  s"  colour=green " search-for
T{ fx-count s" Apple" 0 shown? s" pear" 1 shown? s" 2 files found" status? -> 2 true true true }T
T{ fx-title s" Found:  colour=green" text= fx-path c@ fx-selected -> true 0 0 }T
set fig colour=green
T{ disk-changes fx-changes = refresh fx-count -> false 3 }T
s" colour=green taste~SWE" search-for
T{ fx-count s" 1 file found" status? s" pear" choose chosen-file s" pear" text= -> 1 true true }T
s" colour=red" search-for
T{ fx-count s" 0 files found" status? -> 0 true }T
\ After an error, there are no files, and no number either. The error itself is tested on the desktop, below.
s" a-name-that-is-much-too-long-for-it=1" search-for
\ expect: error: the name of an attribute is too long
T{ fx-count s" 0 files found" status? -> 0 false }T
\ Going up shows all files again, and so does an empty query. Any other folder ends the query as well.
s" colour=green" search-for  key-backspace fx-key
T{ fx-query c@ fx-path c@ fx-disks? s" plum" shows 0< -> 0 0 false false }T
s" colour=green" search-for  s"   " search-for
T{ fx-query c@ s" plum" shows 0< -> 0 false }T
s" colour=green" search-for  s" 2:" go-to
T{ fx-query c@ s" kind.txt" shows 0< -> 0 false }T
s" colour=green" search-for  go-to-disks
T{ fx-query c@ s" sixteen" shows 0< -> 0 false }T

\ A folder that cannot be read, and an empty list
s" 2:" go-to  s" circle" choose  enter-key
\ expect: error: the folder is damaged
T{ fx-count fx-selected -> 0 0 }T
' (copy) try
\ expect: error: there is nothing here
key-backspace fx-key
T{ s" 2:" path? fx-count 0> -> true true }T

\ Opening a file shows it in the editor. What is not text stays out of it.
s" kind.txt" choose  enter-key
: editor ( -- program ) s" Editor" check-application entry-word @ ;
: close-editors ( -- ) place-room 0 do i nth-place editor window-of? if i nth-place close-window then loop ;
T{ s" 2:kind.txt" editor window-showing editor last-window = editor window-count -> true 1 }T
s" 1:efi/boot" go-to enter-key
\ expect: error: that is not a text file
here 4 erase here 4 s" zeros" write-file
s" " go-to s" zeros" choose enter-key
\ expect: error: that is not a text file
T{ editor window-count close-editors -> 1 }T
delete zeros

\ Run types a command, which the Forth window then runs. The file is in a folder, and the
\ name gets quotes.
s" 2:" go-to s" forth.fs" choose
' (run) try
create wanted 40 allot
s" load " wanted place-text  char " wanted append-char  s" 2:FORTH.FS" wanted append-text  char " wanted append-char
T{ history-count 1- history-line wanted count text= job @ ' run-command = -> true true }T
job @ execute  0 job !
T{ from-fat -> 99 }T
new
look-at-explorer

\ The window with the mouse: a click selects, and a second one soon after opens.
true canvas
: mouse! ( x y -- ) 2dup to press-y to press-x to mouse-y to mouse-x ;
: draw-on ( pressed? released? window -- )
  dup to top-window to press-window  to mouse-released to mouse-pressed
  explorer-window  false to mouse-pressed false to mouse-released ;
: draw-with ( pressed? released? -- ) explorer-frame draw-on ;
: at ( x y -- ) explorer-frame cell+ @ + title-height + swap explorer-frame @ + swap mouse! ;
: click-row ( row -- ) 20 * bar-height 20 + + 60 swap at true false draw-with ;
s" 3:" go-to
0 to last-click 3 click-row
T{ fx-selected s" 3:" path? -> 3 true }T
0 to last-click 1 click-row
T{ fx-selected s" 3:" path? -> 1 true }T
1 click-row
T{ s" 3:docs" path? -> true }T
\ Below the last entry, there is nothing to select.
0 to last-click 9 click-row
T{ fx-selected -> 0 }T
\ The menus. An open one is a window of its own (menus.fs).
3 text-width constant in-file  8 text-width constant in-go  14 text-width constant in-search
: open-menu ( x -- ) 14 at true false draw-with false true draw-with ;
: item-place ( x n -- x y ) 24 * bar-height + 12 + ;
: choose-item ( x n -- ) over open-menu  item-place at  false true explorer-frame 1+ draw-on ;
in-go 0 choose-item
T{ s" 3:" path? open-bar -> true 0 }T
in-go 2 choose-item
T{ s" shared:" path? -> true }T
in-go 3 choose-item
T{ fx-disks? -> true }T
in-go 1 choose-item
T{ fx-path c@ fx-disks? s" fig" shows 0< -> 0 false false }T

\ The dialog for a query. Enter shows the result in the list and closes it.
: type-in ( key -- ) to ui-key false false draw-with 0 to ui-key ;
: type-text ( text length -- ) bounds ?do i c@ type-in loop ;
: found? ( text length -- flag ) fx-query count text= ;
in-search 0 choose-item
T{ focus fx-field = fx-dialog 0<> -> true true }T
s" colour=green" type-text
T{ fx-field field-text s" colour=green" text= s" " found? -> true true }T
key-enter type-in
T{ fx-count focus fx-path = s" 3 files found" status? fx-dialog -> 3 true true 0 }T
\ It begins with the query that is shown, stays open if nothing is found, and Esc leaves the list as it is.
key-find type-in
T{ fx-field field-text s" colour=green" text= fx-dialog 0<> -> true true }T
char x type-in key-enter type-in
T{ s" colour=greenx" found? fx-count focus fx-field = fx-dialog 0<> -> true 0 true true }T
key-backspace type-in key-enter type-in
T{ fx-count fx-dialog -> 3 0 }T
key-find type-in key-escape type-in
T{ fx-dialog focus fx-path = s" colour=green" found? -> 0 true true }T
\ The list can be used while it is open, and Esc closes it there, too.
key-find type-in  0 to last-click 1 click-row
T{ fx-selected focus fx-path = fx-dialog 0<> -> 1 true true }T
key-escape type-in
T{ fx-dialog -> 0 }T
\ Its buttons and its x belong to a window of its own. The place of a press counts there.
: in-dialog-at ( x y -- ) fx-dialog-place window-y @ + title-height + swap fx-dialog-place window-x @ + swap mouse! ;
: press-dialog ( x y -- ) in-dialog-at false true fx-dialog-place draw-on ;
key-find type-in char s type-in char w type-in  60 76 press-dialog
T{ fx-dialog fx-query count s" colour=greensw" text= -> ' draw-find true }T
160 76 press-dialog
T{ fx-dialog focus fx-path = closed -> 0 true false }T
key-find type-in  fx-dialog-place window-width @ 16 - -16 press-dialog
T{ fx-dialog closed -> 0 false }T
\ The desktop raises the window that was pressed, also if that is the dialog.
key-find type-in  100 90 in-dialog-at true false fx-dialog-place draw-on
T{ current-window fx-dialog-place = -> true }T
key-escape type-in
in-search 1 choose-item
T{ s" " found? fx-count 3 > -> true true }T
fx-path to focus
\ The dialog for attributes. It begins with two empty fields, for a new attribute. Enter leads to the second
\ one, and then sets it. The first four attributes are there for every file.
s" pear" choose  in-file 4 choose-item
T{ at-file count s" pear" text= at-count at-selected focus at-name = -> true 6 -1 true }T
: pear-has ( attribute length value length -- flag )
  2swap s" pear" attribute if text= else 2drop false then ;
: field-is ( text length field -- flag ) field-text text= ;
s" Price" type-text key-enter type-in
T{ focus at-value = -> true }T
s" 12 cents" type-text key-enter type-in
T{ s" price" s" 12 cents" pear-has at-count at-selected s" changed" status? -> true 7 6 true }T
\ The arrows go through the list and fill the fields. Tab goes from one field to the other.
key-up type-in
T{ s" taste" at-name field-is s" sweet" at-value field-is -> true true }T
9 type-in
T{ focus at-name = -> true }T
9 type-in key-clear type-in s" sour" type-text key-enter type-in
T{ s" taste" s" sour" pear-has at-count at-selected -> true 7 5 }T
key-down type-in key-down type-in
T{ at-selected s" Price" at-name field-is -> 6 true }T
\ Remove, and New for the next one
220 288 press-dialog
T{ s" price" s" pear" attribute at-count at-selected s" removed" status? -> false 6 -1 true }T
220 288 press-dialog
\ expect: error: there is no attribute of that name
30 288 press-dialog
T{ s" " at-name field-is focus at-name = -> true true }T
\ Clicking a row chooses it. This is the one of the colour.
0 at-top !  100 12 4 20 * + 10 + in-dialog-at true false fx-dialog-place draw-on
T{ at-selected s" green" at-value field-is focus at-value = -> 4 true true }T
\ What cannot be set stays as it is, and the button Set does the same as Enter.
: try-to-set ( name length value length -- ) at-value set-field at-name set-field  120 288 press-dialog ;
s" size" s" 5" try-to-set
\ expect: error: that attribute cannot be set
s" two words" s" 5" try-to-set
\ expect: error: that is no name for an attribute
s" " s" 5" try-to-set
\ expect: error: an attribute needs a name
s" colour" s" " try-to-set
\ expect: error: an attribute needs a value
create quoted char a c, char " c,
s" colour" quoted 2 try-to-set
\ expect: error: a value cannot have quotes
s" name" s" fig" try-to-set
\ expect: error: that file exists already
T{ s" colour" s" green" pear-has at-count at-file count s" pear" text= -> true 6 true }T
\ With another name, the dialog and the list stay with the file.
s" name" s" a pear" try-to-set
T{ at-file count s" a pear" text= chosen-file s" a pear" text= s" pear" file-exists? -> true true false }T
s" name" s" pear" try-to-set
T{ chosen-file s" pear" text= -> true }T
\ It stays with its file when another one is chosen, and follows changes from elsewhere.
s" fig" choose
set pear extra=1
false false draw-with
T{ at-file count s" pear" text= at-count -> true 7 }T
set pear extra=
\ A list that is longer than the dialog scrolls.
: many-settings s" a=1 b=2 c=3 d=4 e=5 f=6" s" pear" set-attributes ; many-settings
false false draw-with  : go-down 20 0 do key-down type-in loop ; go-down
T{ at-count at-selected at-top @ s" f" at-name field-is -> 12 11 4 true }T
set pear a= b= c= d= e= f=
false false draw-with
T{ at-count at-selected -> 6 5 }T
key-escape type-in
T{ fx-dialog focus fx-path = -> 0 true }T
\ Files on other disks have attributes that cannot be changed. The message needs two lines. Folders have none.
s" 2:" go-to s" kind.txt" choose  in-file 4 choose-item
T{ at-count fx-dialog 0<> -> 4 true }T
s" colour" s" red" try-to-set
\ expect: error: only files on the data disk can have attributes of their own
key-escape type-in
s" docs" choose  in-file 4 choose-item
\ expect: error: that is a folder
T{ fx-dialog -> 0 }T
\ The window makes a new list when a file has come.
s" " go-to
s" x" s" quince" write-file
T{ s" quince" shows false false draw-with s" quince" shows 0< -> -1 false }T
\ That must not wipe away what the button Copy has to say.
s" 2:" go-to s" lower.txt" choose
in-file 3 choose-item false false draw-with
T{ s" copied to data:" status? s" lower.txt" file-exists? -> true true }T
delete lower.txt
\ Close, which the desktop does after the frame
T{ in-file 6 choose-item closed false to closed -> true }T
false canvas page

\ An error is shown in the window as well. That comes from the output of the desktop.
gui
s" 2:" go-to  s" circle" choose  ' (copy) try  s" that is a folder" status? .
\ expect: error: that is a folder
\ expect: -1  ok
s" a-name-that-is-much-too-long-for-it=1" search-for  s" the name of an attribute is too long" status? .
\ expect: error: the name of an attribute is too long
\ expect: -1  ok
console

\ In its process, the window has a list and a folder of its own.
true canvas
: host ( -- host ) ['] explorer-window find-host ;
: inside ( address -- n ) host host-process @ get-value ;
: value-of ( xt -- n ) >body inside ;
: text-of ( address -- text length ) 256 host host-process @ from-process drop count ;
: path-is ( text length -- flag ) fx-path text-of text= ;
: frame-on ( key pressed? released? window -- )
  dup to top-window to press-window  to mouse-released to mouse-pressed to ui-key
  begin-hosts host host-process @ wait-for-process host show-host
  0 to ui-key  false to mouse-pressed false to mouse-released ;
: frame-with ( key pressed? released? -- ) explorer-frame frame-on ;
: open-explorer ( -- ) ['] begin-explorer ['] explorer-window open-prepared  fx-path to focus ;
' explorer-window allow-commands
: type-key ( key -- ) fx-path to focus  false false frame-with ;
: place-is ( text length -- flag ) fx-place 1+ text-of text= ;    \ in the note
s" " s" Files" keep-note  s" 3:" go-to
open-explorer
T{ s" " path-is ' fx-count value-of 5 > fx-path count s" 3:" text= focus fx-path = -> true true true true }T
key-backspace type-key
T{ ' fx-disks? value-of s" Files" note drop c@ 1 = fx-disks? -> true true false }T
\ Going into a disk and a folder there. The third disk is the first one of fat.fs.
key-home type-key key-down type-key key-down type-key key-enter type-key
T{ ' fx-disks? value-of s" Files" note drop c@ s" TWELVE:" place-is -> false 0 true }T
T{ fx-other text-of s" TWELVE:" text= -> true }T
key-home type-key key-down type-key key-enter type-key
T{ s" TWELVE:DOCS" path-is s" TWELVE:DOCS" place-is -> true true }T
\ An error in a service is shown in the window.
: status-is ( text length -- flag ) fx-status text-of text= ;
s" 2:" ' explorer-window find-host host-process @ mail 2 0 ' go-to ' explorer-window find-host host-process @ in-process
key-home type-key
: item-in ( x n -- ) \ chooses it from a menu
  over 14 at 0 true false frame-with 0 false true frame-with
  item-place at 0 false true explorer-frame 1+ frame-on ;
in-file 3 item-in
\ expect: error: that is a folder
\ Copying, and then deleting the copy
: choose-in ( name length -- )
  host host-process @ mail 2 0 ['] choose host host-process @ in-process ;
s" kind.txt" choose-in  in-file 3 item-in
T{ s" kind.txt" file-exists? -> true }T
s" " host host-process @ mail 2 0 ' go-to host host-process @ in-process
s" kind.txt" choose-in  in-file 5 item-in
T{ s" kind.txt" file-exists? ' fx-sure value-of -> true true }T
\ Holding the key down only repeats the question. Other keys take it back.
key-delete type-key key-delete type-key
T{ s" kind.txt" file-exists? ' fx-sure value-of -> true true }T
key-down type-key
T{ ' fx-sure value-of fx-status text-of nip s" kind.txt" file-exists? -> false 0 true }T
s" kind.txt" choose-in  key-delete type-key  key-enter type-key
T{ s" kind.txt" file-exists? -> false }T
\ A query there
key-find type-key
T{ focus fx-field = -> true }T
: type-query s" colour=green" bounds ?do i c@ false false frame-with loop key-enter false false frame-with ;
type-query
T{ ' fx-count value-of fx-query text-of s" colour=green" text= focus fx-path = ' fx-dialog value-of -> 3 true true 0 }T
key-backspace type-key
T{ fx-query text-of nip ' fx-count value-of 3 > -> 0 true }T
\ Attributes there
s" pear" choose-in  in-file 4 item-in
: type-there bounds ?do i c@ false false frame-with loop ;
s" weight" type-there key-enter false false frame-with s" 200" type-there key-enter false false frame-with
T{ s" weight" s" 200" pear-has ' at-count value-of -> true 7 }T
key-escape false false frame-with
T{ ' fx-dialog value-of focus fx-path = -> 0 true }T
\ A file that comes from elsewhere appears in the next frame.
T{ ' fx-count value-of  s" x" s" zebra" write-file  0 false false frame-with  ' fx-count value-of swap - -> 1 }T
\ Run leaves a command for the Forth window, which gets the keys.
s" zebra" choose-in  in-file 2 item-in
T{ job @ ' run-command = newest-app prompt-program window-of? history-count 1- history-line nip s" load 'zebra'" nip = -> true true true }T
0 job !
\ Open starts an editor, which needs a process as well.
s" zebra" choose-in key-enter type-key
T{ s" zebra" editor window-showing 0<> ' app-focus >body editor last-window window-process get-value focus = -> true true }T
close-editors
\ Opened again, it shows the folder that was shown last.
s" 2:docs" host host-process @ mail 2 0 ' go-to host host-process @ in-process  0 false false frame-with
' explorer-window close-window
T{ ' explorer-window own-host -> 0 }T
open-explorer
T{ s" 2:docs" path-is -> true }T
' explorer-window close-window
T{ first-process @ before = -> true }T
app-count 1- remove-app
false canvas page
delete zebra
delete quince
delete pear
delete apple
delete fig
delete plum
new

\ The list follows the size of the window, and the chosen file stays visible.
look-at-explorer fx-init s" 3:many files" go-to
: size-explorer ( columns rows -- )
  line-height * bar-height + 80 + explorer-frame window-height !  text-width 56 + explorer-frame window-width !
  60 explorer-frame window-y !  20 explorer-frame window-x !  fit-explorer ;
100 fx-select
: choice-visible? ( -- flag ) fx-selected fx-top @ - fx-rows 0 swap within ;
T{ 70 25 size-explorer fx-columns fx-rows choice-visible? -> 70 25 true }T
T{ 48 10 size-explorer fx-columns fx-rows choice-visible? -> 48 10 true }T
46 16 size-explorer  s" " go-to
