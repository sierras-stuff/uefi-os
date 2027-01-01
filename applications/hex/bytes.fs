\ The bytes of the file, the cursor, and changes

16 constant hx-columns                   \ bytes in a row
22 constant hx-rows                      \ rows that are visible

memory: hx-memory
0 value hx-length
0 value hx-cursor                        \ the offset of a byte
variable hx-top                          \ the first visible row
false value hx-text?                     \ whether typing changes the characters instead of the numbers
false value hx-second?                   \ whether the next digit is the second one of its byte
false value same-edit?                   \ whether the first digit of this byte has made the last change
0 value hx-found                         \ how many bytes from the cursor on are a match (find.fs)

: hx-bytes ( -- address ) hx-memory memory-at @ ;
: hx-at    ( offset -- address ) hx-bytes + ;
: hx-lines ( -- n ) hx-length hx-columns 1- + hx-columns / ;

: scroll-bytes ( rows -- ) hx-top @ +  hx-lines hx-rows - min  0 max  hx-top ! ;
: show-byte ( -- ) \ scrolls to the cursor
  hx-cursor hx-columns / { row }
  hx-top @  row min  row hx-rows - 1+ max  hx-top ! ;
: go-to-byte ( offset -- ) \ or the nearest one that there is
  hx-length 1- min 0 max to hx-cursor  false to hx-second?  false to same-edit?
  0 to hx-found  show-byte ;

\ The number that begins at the cursor and has N bytes, with the lowest one first
: value-fits? ( n -- flag ) hx-cursor + hx-length > 0= ;
: value-here { n | number -- number }
  0 to number
  n begin dup while 1-  dup hx-cursor + hx-at c@  number 8 lshift or to number repeat drop  number ;

\ ---- Changes. Each has its place and the byte before and after it. Those that undo has taken back stay in the list for
\ redo, until there is a new one.

structure
  cell: edit-place
  c: edit-old
  c: edit-new
  6 bytes: edit-unused
end-structure edit-size
memory: edits
0 value edits-done                       \ those that undo can take back
0 value edits-made                       \ the same, and those that redo can repeat
: edit ( n -- edit ) edit-size * edits memory-at @ + ;
: room-for-edit? ( -- flag )
  edits-done 1+ edit-size * edits ['] need-memory catch if 2drop say-error false else drop true then ;

: add-edit { byte | this -- }
  room-for-edit? 0= if exit then
  edits-done edit to this
  hx-cursor this edit-place !  hx-cursor hx-at c@ this edit-old c!  byte this edit-new c!
  1 +to edits-done  edits-done to edits-made
  byte hx-cursor hx-at c!  doc-touch ;
: change-byte ( byte -- ) \ at the cursor
  hx-length 0= if drop exit then
  same-edit? if dup edits-done 1- edit edit-new c!  hx-cursor hx-at c!  doc-touch exit then
  dup hx-cursor hx-at c@ = if drop else add-edit then ;
: type-byte ( byte -- ) false to same-edit?  change-byte  hx-cursor 1+ go-to-byte ;

\ Both digits of a byte are one change.
: type-digit { n | byte before -- }
  hx-length 0= if exit then
  hx-cursor hx-at c@ to byte
  hx-second? if
    byte $f0 and n or change-byte  hx-cursor 1+ go-to-byte
  else
    edits-done to before  false to same-edit?  byte $0f and n 4 lshift or change-byte
    edits-done before > to same-edit?  0 to hx-found  true to hx-second?
  then ;

: take-back ( -- )
  edits-done 0= if s" there is nothing to undo" say exit then
  -1 +to edits-done  edits-done edit { this }
  this edit-place @ go-to-byte  this edit-old c@ hx-cursor hx-at c!  doc-touch ;
: repeat-edit ( -- )
  edits-done edits-made = if s" there is nothing to redo" say exit then
  edits-done edit { this }  1 +to edits-done
  this edit-place @ go-to-byte  this edit-new c@ hx-cursor hx-at c!  doc-touch ;

\ ---- What the library documents needs

: hx-take { text size same? -- }
  size 1 max hx-memory need-memory drop
  text hx-bytes size move  size to hx-length
  0 to edits-done  0 to edits-made
  same? if hx-cursor else 0 then go-to-byte  0 scroll-bytes ;
: hx-contents ( -- address length ) hx-bytes hx-length ;
: hx-empty? ( -- flag ) true ;           \ Bytes only come from a file, so without one, there are none.
: hx-init ( -- )
  false to new-files?  s" Hex editor" ['] hx-take ['] hx-contents ['] hx-empty? document-kind  doc-init
  false to hx-text?  s" " false hx-take ;
