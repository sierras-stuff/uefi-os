\ The window of the hex editor: an offset, 16 bytes as numbers, and the same as characters in each row

\ ---- Places. A byte takes less than three characters, so that a row fits on a small screen.

40 constant rows-y                       \ below the menu bar
40 constant byte-width
12 constant middle-gap                   \ after 8 bytes
16 8 text-width + 24 + constant bytes-x
bytes-x hx-columns byte-width * + middle-gap + 16 + constant text-x
text-x hx-columns text-width + constant right-x
: hx-height ( -- n ) hx-rows line-height * ;
100 90 right-x 40 +  rows-y hx-height + 110 +  window: hex-frame    \ also FOCUS for the bytes
0 0 0 0 window: hx-dialog-place

: byte-x ( column -- x ) dup byte-width * bytes-x +  swap 7 > if middle-gap + then ;
: char-x ( column -- x ) text-width text-x + ;
: row-y  ( row -- y ) line-height * rows-y + ;

\ ---- Dialogs. One is open at a time, and the bytes can be used meanwhile.

0 value hx-dialog                        \ the word that draws it, or 0
: open-hx-dialog ( xt -- )
  to hx-dialog  0 doc-status c!
  hex-frame window-x @ 420 + hx-dialog-place window-x !  hex-frame window-y @ 90 + hx-dialog-place window-y ! ;
: close-hx-dialog ( -- ) 0 to hx-dialog  hex-frame to focus ;
: hx-dialog-window ( title length height xt -- )
  >r title-height + hx-dialog-place window-height !  624 hx-dialog-place window-width !
  hx-dialog-place r> inner-window if close-hx-dialog then ;

: find-contents ( -- )
  pattern-field 16 16 592 dialog-field if find-next then
  s" Text" find-text 16 64 checkbox
  s" Next" 170 60 100 32 button if find-next then
  s" Previous" 280 60 160 32 button if find-previous then
  doc-status c@ if doc-status count else
    find-text @ if s" Capital letters matter" else s" Two digits per byte, such as 4d 5a" then
  then 36 min 16 106 label ;
: draw-find ( -- ) s" Find" 134 ['] find-contents hx-dialog-window ;
: start-finding ( -- ) \ for what the cursor is in
  pattern-field field-text nip 0= if hx-text? find-text ! then
  ['] draw-find open-hx-dialog  pattern-field to focus ;

: try-offset ( -- ) ['] (go) catch if say-error else close-hx-dialog then ;
: offset-contents ( -- )
  offset-field 16 16 400 dialog-field if try-offset exit then
  s" Go" 430 16 80 32 button if try-offset exit then
  doc-status c@ if doc-status count else s" Hexadecimal, or decimal with #" then 36 min 16 62 label ;
: draw-offset-dialog ( -- ) s" Go to offset" 90 ['] offset-contents hx-dialog-window ;
: start-offset ( -- )
  ['] draw-offset-dialog open-hx-dialog  offset-field clear-field  offset-field to focus ;
: dialog-focus? ( -- flag ) focus pattern-field =  focus offset-field = or ;

\ ---- Keys

7 constant key-find-next                 \ Ctrl-G
11 constant key-offset                   \ Ctrl-K

: start-of-row ( -- offset ) hx-cursor dup hx-columns mod - ;
: move-by ( n -- ) \ in steps of rows, it stays in its column
  hx-cursor + dup 0 hx-length within if go-to-byte else drop then ;
: move-page { rows | target -- }
  hx-cursor rows hx-columns * + to target
  begin target 0< while hx-columns +to target repeat
  begin target hx-length < 0=  target hx-columns < 0= and while hx-columns negate +to target repeat
  target go-to-byte ;
: hx-type ( key -- )
  hx-text? if dup printable? if type-byte else drop then exit then
  digit-of if type-digit then ;
: other-side ( -- ) hx-text? 0= to hx-text?  hx-cursor go-to-byte ;    \ from the numbers to the characters, or back
: move-cursor ( key -- moved? )
  true swap case
    key-left      of -1 move-by endof
    key-right     of 1 move-by endof
    key-up        of hx-columns negate move-by endof
    key-down      of hx-columns move-by endof
    key-page-up   of 1 hx-rows - move-page endof
    key-page-down of hx-rows 1- move-page endof
    key-home      of start-of-row go-to-byte endof
    key-end       of start-of-row hx-columns 1- + go-to-byte endof
    key-backspace of -1 move-by endof
    nip false swap
  endcase ;
: selecting-key ( key -- ) \ With Shift, moving selects.
  hx-length 0= if drop exit then
  set-mark hx-mark { mark }  unshifted move-cursor drop  mark to hx-mark ;
: hx-key ( key -- )
  dup key-shift and if selecting-key tell-state exit then
  dup move-cursor if drop exit then
  case
    key-tab       of other-side endof
    key-copy      of copy-bytes endof
    key-paste     of paste-bytes endof
    key-undo      of take-back endof
    key-redo      of repeat-edit endof
    key-open      of open-dialog-here endof
    key-save      of doc-save endof
    key-find      of start-finding endof
    key-find-next of find-next endof
    key-offset    of start-offset endof
    key-switch    of next-window endof
    dup hx-type
  endcase  tell-state ;
\ Those that also work while a field of a dialog has the focus
: dialog-key? ( key -- flag )
  case
    key-escape    of close-hx-dialog true endof
    key-find      of start-finding true endof
    key-find-next of find-next true endof
    key-offset    of start-offset true endof
    key-save      of doc-save true endof
    key-switch    of next-window true endof
    false swap
  endcase ;
: send-key ( -- )
  ui-key 0= if exit then
  dialog-focus? if ui-key dialog-key? else
    hex-frame key-for? dup if ui-key hx-key then
  then if 0 to ui-key then ;

\ ---- The mouse

: mouse-column { | x -- column } \ on the side where typing goes
  mouse-x origin-x - to x
  hx-text? if x text-x - 0 max char-size / else
    x bytes-x - 0 max to x
    x 8 byte-width * > if x middle-gap - to x then  x byte-width /
  then hx-columns 1- min ;
: mouse-byte ( -- offset )
  mouse-y ry - line-height /  mouse-y ry < if 1- then  hx-top @ + 0 max  hx-columns * mouse-column +
  hx-length 1- min ;
: click-byte ( -- )
  hex-frame to focus  mouse-x origin-x - text-x < 0= to hx-text?  mouse-byte go-to-byte ;
\ Selects from where the button went down. Above and below the bytes, this scrolls.
: drag-bytes ( -- ) mouse-byte dup hx-cursor = if drop else select-to then ;

\ ---- Drawing

: put-text ( text length colour x y -- ) origin-y + swap origin-x + swap draw-text ;
: put-box ( colour x y width height -- ) >r >r origin-y + swap origin-x + swap r> r> box ;
\ The cursor is on both sides. The darker one shows where typing goes. What is selected is dark on both.
: draw-mark { offset y | column -- }
  offset selection over + within 0= if exit then
  offset hx-columns mod to column
  hx-text? 0= selected? or if selection-colour else button-colour then  column byte-x 4 -  y  byte-width  line-height  put-box
  hx-text? selected? or if selection-colour else button-colour then  column char-x  y  char-size  line-height  put-box ;
: draw-byte { offset y | byte column -- } \ Zeros are paler, so that the rest is easy to find.
  offset hx-at c@ to byte  offset hx-columns mod to column
  offset y draw-mark
  byte 2 hex-text  byte if text-colour else edge-colour then  column byte-x  y 2 +  put-text ;
create row-text hx-columns allot
: draw-row { row | start count y -- }
  row hx-top @ + hx-columns * to start
  hx-length start - hx-columns min to count
  count 0> 0= if exit then
  row row-y to y
  start 8 hex-text  edge-colour  16  y 2 +  put-text
  count 0 do
    start i + y draw-byte
    start i + hx-at c@ dup printable? 0= if drop [char] . then  row-text i + c!
  loop
  row-text count text-x y 2 + label ;
: draw-hx-cursor { | row column x -- } \ a line under the digit or the character
  hx-cursor hx-columns /mod hx-top @ - to row to column
  row 0 hx-rows within  focus hex-frame = and  blink? and  hx-length 0<> and 0= if exit then
  hx-text? if column char-x else column byte-x  hx-second? if char-size + then then to x
  accent-colour  x  row row-y line-height + 2 -  char-size 2  put-box ;
: draw-bytes ( -- )
  16 rows-y right-x 16 - hx-height place
  mouse-pressed hover? and hx-length 0<> and if click-byte else
    mouse-pressed hover? and if hex-frame to focus then
    held? focus hex-frame = and hx-length 0<> and if drag-bytes then
  then
  focus hex-frame = pane
  hx-length 0= if
    doc-name c@ if s" The file is empty" else s" Ctrl-O opens a file" then  24 rows-y 8 + label
  then
  hx-rows 0 do i draw-row loop  draw-hx-cursor ;

\ ---- Below the bytes: where the cursor is, what the numbers there are, and a message

create hx-line 120 allot
: begin-line ( text length -- ) hx-line place-text ;
: add-text ( text length -- ) hx-line append-text ;
: unsigned-text ( n -- text length ) \ N>TEXT takes the highest bit for a sign.
  number-digits 24 + { n end | at -- text length }
  end to at
  begin -1 +to at  n 10 umod [char] 0 + at c!  n 10 u/ to n  n 0= until  at end at - ;
: add-number ( n -- ) unsigned-text add-text ;
: add-value { bytes -- }
  bytes 1 > if s"   " add-text then
  bytes 8 * add-number  bytes 1 = if s"  bits: " else s" : " then add-text
  bytes value-fits? if bytes value-here add-number else s" -" add-text then ;
: describe-place ( -- text length )
  s" Offset " begin-line  hx-cursor 8 hex-text add-text  s"  = " add-text  hx-cursor add-number
  s"  of " add-text  hx-length add-number
  selected? if s" , selected: " add-text  selection nip add-number then  hx-line count ;
: describe-values ( -- text length )
  s" " begin-line  1 add-value 2 add-value 4 add-value 8 add-value  hx-line count ;
: draw-below ( -- )
  hx-length if
    describe-place 16 rows-y hx-height + 10 + label
    describe-values 16 rows-y hx-height + 32 + label
  then
  hx-dialog 0= if doc-status count 16 rows-y hx-height + 54 + label then ;

\ ---- The menus and the window

: hx-press ( key -- ) hex-frame to focus hx-key ;    \ as if it had been typed
: hx-close ( -- ) true to closed ;
: to-start ( -- ) 0 go-to-byte ;
: to-end   ( -- ) hx-length go-to-byte ;
items: hx-file-items
  key-open      presses: Open...|Ctrl-O
  key-save      presses: Save|Ctrl-S
  ' name-dialog-here runs: Save as...
  ' hx-close    runs: Close
items: hx-edit-items
  key-undo      presses: Undo|Ctrl-Z
  key-redo      presses: Redo|Ctrl-Y
  key-copy      presses: Copy|Ctrl-C
  key-paste     presses: Paste|Ctrl-V
  ' select-all  runs: Select all
  key-tab       presses: Other side|Tab
items: hx-go-items
  key-find      presses: Find...|Ctrl-F
  key-find-next presses: Next|Ctrl-G
  ' find-previous runs: Previous
  key-offset    presses: Offset...|Ctrl-K
  ' to-start    runs: Start
  ' to-end      runs: End
: draw-menus ( -- )
  hex-frame window-width @ menu-bar
  s" File" menu if hx-file-items ['] hx-press menu-items then
  s" Edit" menu if hx-edit-items ['] hx-press menu-items then
  s" Go" menu if hx-go-items ['] hx-press menu-items then ;

create hx-title 80 allot
: title-text ( -- text length )
  s" Hex editor" hx-title place-text
  doc-name c@ if s" : " hx-title append-text  doc-name count 45 min hx-title append-text then
  doc-changed if s"  (changed)" hx-title append-text then  hx-title count ;
: fit-hex ( -- ) \ The width follows from the 16 bytes in a row.
  0 260 hex-frame resizable
  hex-frame window-height @ rows-y - 110 - line-height /  dup hx-rows <> if to hx-rows 0 scroll-bytes else drop then ;
: draw-hex ( -- )
  fit-hex  title-text hex-frame window  send-key
  wheel-here ?dup if 3 * scroll-bytes then
  hx-top hx-lines hx-rows right-x 12 + rows-y 2 - hx-height 4 + scrollbar
  draw-bytes draw-below draw-menus
  hx-dialog ?dup if execute then  tell-state
  \ The desktop raises the window that was pressed. This one can have two.
  hx-dialog 0<> press-window hx-dialog-place = and if hx-dialog-place else hex-frame then to current-window ;

\ ---- What the application file names

: show-hex ( -- )
  hx-init  0 to hx-dialog  hex-frame begin-document
  hex-frame copies-at  ['] draw-hex draw-with  hex-frame to focus ;
: open-bytes ( name length -- ) doc-open  hex-frame to focus ;

export show-hex open-bytes
