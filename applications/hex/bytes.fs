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
0 value hx-found                         \ how many bytes from the cursor on are a match (find.fs), or were pasted
-1 value hx-mark                         \ where selecting began, or -1

: hx-bytes ( -- address ) hx-memory memory-at @ ;
: hx-at    ( offset -- address ) hx-bytes + ;
: hx-lines ( -- n ) hx-length hx-columns 1- + hx-columns / ;

: scroll-bytes ( rows -- ) hx-top @ +  hx-lines hx-rows - min  0 max  hx-top ! ;
: show-byte ( -- ) \ scrolls to the cursor
  hx-cursor hx-columns / { row }
  hx-top @  row min  row hx-rows - 1+ max  hx-top ! ;
: go-to-byte ( offset -- ) \ or the nearest one that there is
  hx-length 1- min 0 max to hx-cursor  false to hx-second?  false to same-edit?
  0 to hx-found  -1 to hx-mark  show-byte ;

\ What is selected reaches from one byte to another one, in either order, and has both. Otherwise it is a match, or only
\ the byte at the cursor.
: selection ( -- offset length )
  hx-mark 0< if hx-cursor  hx-found 1 max  hx-length hx-cursor - min exit then
  hx-mark hx-cursor min  hx-mark hx-cursor - abs 1+ ;
: selected? ( -- flag ) hx-found 0<>  hx-mark 0< 0=  or ;
\ Where selecting begins. From a match, it goes on at the other end.
: set-mark ( -- )
  hx-mark 0< 0= if exit then  hx-cursor to hx-mark
  hx-found if hx-cursor hx-found + 1- to hx-cursor  0 to hx-found then ;
: select-to ( offset -- ) set-mark hx-mark { mark } go-to-byte  mark to hx-mark ;
: select-all ( -- ) \ without scrolling
  hx-length 0= if exit then  hx-cursor go-to-byte  0 to hx-mark  hx-length 1- to hx-cursor ;

\ The number that begins at the cursor and has N bytes, with the lowest one first
: value-fits? ( n -- flag ) hx-cursor + hx-length > 0= ;
: value-here { n | number -- number }
  0 to number
  n begin dup while 1-  dup hx-cursor + hx-at c@  number 8 lshift or to number repeat drop  number ;

\ ---- Changes. Each has its place, the byte before and after it, and whether it belongs to the same step as the one before,
\ as for bytes that were pasted. Those that undo has taken back stay in the list for redo, until there is a new one.

structure
  cell: edit-place
  c: edit-old
  c: edit-new
  c: edit-joined
  5 bytes: edit-unused
end-structure edit-size
memory: edits
0 value edits-done                       \ those that undo can take back
0 value edits-made                       \ the same, and those that redo can repeat
: edit ( n -- edit ) edit-size * edits memory-at @ + ;
: room-for-edits? ( n -- flag )
  edits-done + edit-size * edits ['] need-memory catch if 2drop say-error false else drop true then ;

: add-edit { byte place joined? | this -- } \ There has to be room for it.
  edits-done edit to this
  place this edit-place !  place hx-at c@ this edit-old c!  byte this edit-new c!  joined? this edit-joined c!
  1 +to edits-done  edits-done to edits-made
  byte place hx-at c!  doc-touch ;
: change-byte ( byte -- ) \ at the cursor
  hx-length 0= if drop exit then
  same-edit? if dup edits-done 1- edit edit-new c!  hx-cursor hx-at c!  doc-touch exit then
  dup hx-cursor hx-at c@ = if drop exit then
  1 room-for-edits? if hx-cursor false add-edit else drop then ;
: type-byte ( byte -- ) false to same-edit?  change-byte  hx-cursor 1+ go-to-byte ;

\ Both digits of a byte are one change.
: type-digit { n | byte before -- }
  hx-length 0= if exit then
  -1 to hx-mark  hx-cursor hx-at c@ to byte
  hx-second? if
    byte $f0 and n or change-byte  hx-cursor 1+ go-to-byte
  else
    edits-done to before  false to same-edit?  byte $0f and n 4 lshift or change-byte
    edits-done before > to same-edit?  0 to hx-found  true to hx-second?
  then ;

\ Writes N bytes from OFFSET on over others, as one step. All of them have to fit.
: put-bytes { address n offset | joined? -- }
  n room-for-edits? 0= if exit then
  false to joined?
  n 0 ?do
    address i + c@  dup offset i + hx-at c@ = if drop else offset i + joined? add-edit  true to joined? then
  loop
  offset go-to-byte  n to hx-found ;

\ Undo and redo take a whole step, and end at its first byte.
: take-back { | this -- }
  edits-done 0= if s" there is nothing to undo" say exit then
  begin
    -1 +to edits-done  edits-done edit to this
    this edit-old c@ this edit-place @ hx-at c!
  this edit-joined c@ 0= until
  this edit-place @ go-to-byte  doc-touch ;
: next-joined? ( -- flag ) edits-done edits-made < if edits-done edit edit-joined c@ 0<> else false then ;
: repeat-edit { | first this -- }
  edits-done edits-made = if s" there is nothing to redo" say exit then
  edits-done edit edit-place @ to first
  begin
    edits-done edit to this  1 +to edits-done
    this edit-new c@ this edit-place @ hx-at c!
  next-joined? 0= until
  first go-to-byte  doc-touch ;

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
