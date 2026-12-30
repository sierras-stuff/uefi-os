\ The file explorer. The words behind its keys and buttons, and then the window itself with a
\ simulated mouse. The FAT disks are those of fat.fs.
new
look-inside
ed-here           \ see tests/editor.fs

allow-writing 2:

\ The shared folder. The list goes by the names, and folders come first.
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

\ Going down into folders and up again, to the list of the disks and to the shared folder
s" 3:" go-to
: choose ( name length -- ) shows fx-select ;
: path? ( text length -- flag ) fx-path count text= ;
s" docs" choose  key-enter fx-key
s" letters" choose  key-enter fx-key
T{ s" 3:docs/letters" path? s" first.txt" shows -> true 0 }T
key-backspace fx-key
T{ s" 3:docs" path? -> true }T
key-backspace fx-key key-backspace fx-key key-backspace fx-key
T{ fx-disks? s" shared" shows 0> s" sixteen" shows 0> -> true true true }T
s" sixteen" choose  key-enter fx-key
T{ s" sixteen:" path? s" kind.txt" shows 0> -> true true }T
go-to-disks s" shared" choose key-enter fx-key
T{ fx-path c@ fx-disks? s" pear" shows 0< -> 0 false false }T
s" shared:docs" go-to
T{ s" docs" path? s" read me.txt" shows 0< fx-title s" Files: shared:docs" text= -> true false true }T
key-backspace fx-key
T{ fx-path c@ fx-disks? -> 0 false }T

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

\ Copying a file to the shared folder, which works once
: status? ( text length -- flag ) fx-status count text= ;
s" 2:" go-to  s" kind.txt" choose
' (copy) try
T{ s" copied to shared:" status? s" kind.txt" file-exists? -> true true }T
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

\ The list follows what happens to the files. Deleting needs two clicks in a row.
s" " go-to
s" kind.txt" choose
' (delete) try
T{ fx-sure s" kind.txt" file-exists? -> true true }T
key-up fx-key
T{ fx-sure -> false }T
s" kind.txt" choose ' (delete) try ' (delete) try
T{ s" kind.txt" file-exists? s" kind.txt" shows fx-sure -> false -1 false }T
T{ disk-changes fx-changes = s" x" s" plum" write-file disk-changes fx-changes = -> true false }T

\ A folder that cannot be read, and an empty list
s" 2:" go-to  s" circle" choose  key-enter fx-key
\ expect: error: the folder is damaged
T{ fx-count fx-selected -> 0 0 }T
' (copy) try
\ expect: error: there is nothing here
key-backspace fx-key
T{ s" 2:" path? fx-count 0> -> true true }T

\ Opening a file shows it in the editor. What is not text stays out of it.
s" kind.txt" choose  key-enter fx-key
T{ ed-text ed-length s" This is FAT12." nip min s" This is FAT12." text= -> true }T
s" 1:efi/boot" go-to key-enter fx-key
\ expect: error: that file is too large to edit
here 4 erase here 4 s" zeros" write-file
s" " go-to s" zeros" choose key-enter fx-key
\ expect: error: that is not a text file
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
look-inside

\ The window with the mouse: a click selects, and a second one soon after opens.
true canvas
: mouse! ( x y -- ) 2dup to press-y to press-x to mouse-y to mouse-x ;
: draw-with ( pressed? released? -- )
  to mouse-released to mouse-pressed
  explorer-frame to top-window explorer-frame to press-window
  explorer-window  false to mouse-pressed false to mouse-released ;
: at ( x y -- ) explorer-frame cell+ @ + title-height + swap explorer-frame @ + swap mouse! ;
: click-row ( row -- ) 20 * 20 + 60 swap at true false draw-with ;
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
\ The button Up
: press-up 40 fx-rows 20 * 40 + at false true draw-with ;
press-up
T{ s" 3:" path? -> true }T
\ The window makes a new list when a file has come.
s" " go-to
s" x" s" quince" write-file
T{ s" quince" shows false false draw-with s" quince" shows 0< -> -1 false }T
\ That must not wipe away what the button Copy has to say.
s" 2:" go-to s" lower.txt" choose
: press-copy 340 fx-rows 20 * 40 + at false true draw-with false false draw-with ;
press-copy
T{ s" copied to shared:" status? s" lower.txt" file-exists? -> true true }T
delete lower.txt
false canvas page

\ An error is shown in the window as well. That comes from the output of the desktop.
gui
s" 2:" go-to  s" circle" choose  ' (copy) try  s" that is a folder" status? .
\ expect: error: that is a folder
\ expect: -1  ok
console
delete quince
delete pear
delete apple
delete fig
delete plum
new
look-inside
ed-apart
