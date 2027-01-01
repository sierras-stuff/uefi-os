\ Changing the text of the editor, and taking changes back.
\
\ ED-INSERT and ED-REMOVE make all changes, and write them down. UNDO goes back
\ through this list. What it took back stays in the list for REDO, until there is a
\ new change.
\
\ Each change consists of four cells: its place in the text, the length of what was
\ inserted, which is negative if that was deleted instead, where these characters
\ start in CHANGED-TEXT, and whether it belongs to the same step as the one before.
\ Undo takes back a whole step, such as a line that was typed.

false value ed-changed                   \ differs from the file

structure
  cell: change-place
  cell: change-length
  cell: change-start
  cell: change-joined
end-structure change-size
\ The memory for both moves when it grows, so changes only have offsets. It is not a table, because FORGET searches
\ those for addresses, and many of these numbers would look like one.
memory: changes  memory: changed-memory
: change ( n -- change ) change-size * changes memory-at @ + ;
: changed-text ( -- address ) changed-memory memory-at @ ;

0 value changes-done                     \ those that undo can take back
0 value changes-made                     \ the same, and those that redo can repeat

: changed-text-end ( -- n )
  changes-done if
    changes-done 1- change dup change-start @ swap change-length @ abs +
  else 0 then ;

: forget-changes ( -- ) 0 to changes-done  0 to changes-made ;

\ Takes the memory for a change before anything is changed. So without enough memory, there is only a message.
: take-room ( added removed -- )
  { added removed }
  ed-length added + 1+ ed-memory need-memory drop
  changed-text-end added + removed + 1+ changed-memory need-memory drop
  changes-done 2 + change-size * changes need-memory drop ;     \ for two changes
: room-for? ( added removed -- flag )
  ['] take-room catch if 2drop say-error false else true then ;

\ Which changes make up a step. Typing continues the last step, unless the cursor was
\ moved in between, and so does deleting.
0 enum: other-step typing-step backspace-step delete-step
other-step value last-step
false value same-step

: new-step  ( kind -- )
  dup other-step <> over last-step = and to same-step  to last-step ;
: end-step  ( -- ) other-step to last-step ;

: add-change { text length place | new -- }
  changes-done change to new
  changed-text-end new change-start !  place new change-place !  length new change-length !
  same-step new change-joined !  true to same-step
  text  new change-start @ changed-text +  length abs move
  1 +to changes-done  changes-done to changes-made ;

\ These only move characters. There is room for them, also when a change is repeated, as the memory never shrinks.
: put-text { text length position -- }
  position ed-at  position length + ed-at  ed-length position - move
  length +to ed-length  text position ed-at length move ;
: take-text { length position -- }
  position length + ed-at  position ed-at  ed-length position - length - move
  length negate +to ed-length ;

: ed-touch ( -- ) true to ed-changed  0 ed-status c! ;

: ed-insert ( address length -- ) \ at the cursor
  dup 0 room-for? 0= if 2drop exit then
  2dup ed-cursor add-change
  tuck ed-cursor put-text  +to ed-cursor  ed-touch ;
: ed-remove { start end | length -- }
  end start - to length  length 0= if exit then
  0 length room-for? 0= if exit then
  start to ed-cursor
  start ed-at length negate start add-change
  length start take-text ed-touch ;
: remove-selection ( -- ) selection ed-remove select-none ;

\ Puts text in the place of the selection.
: ed-replace ( address length -- )
  dup selection swap - room-for? if remove-selection ed-insert else 2drop then ;
create typed-char 1 allot
: ed-type ( char -- ) typed-char c!  typed-char 1 ed-replace ;

\ Undo and redo

: repeat-change { which backwards? | length -- }
  which change-length @  backwards? if negate then to length
  which change-place @ to ed-cursor
  length 0< if length negate ed-cursor take-text else
    which change-start @ changed-text +  length ed-cursor put-text  length +to ed-cursor
  then ;

: ed-undo ( -- )
  end-step select-none
  changes-done 0= if s" there is nothing to undo" say exit then
  begin
    -1 +to changes-done
    changes-done change  dup true repeat-change
    change-joined @ 0=  changes-done 0= or
  until ed-touch ;

: next-joined? ( -- flag ) \ whether redo has to go on
  changes-done changes-made < if changes-done change change-joined @ else false then ;
: ed-redo ( -- )
  end-step select-none
  changes-done changes-made = if s" there is nothing to redo" say exit then
  begin
    changes-done change false repeat-change  1 +to changes-done
  next-joined? 0= until ed-touch ;

\ The clipboard

: (copy) ( -- ) selection over - swap ed-at swap clip! ;
: copied? ( -- flag ) \ A cut must not lose a text that the clipboard has no room for.
  selected? 0= if true exit then
  ['] (copy) catch if say-error false else true then ;
: ed-copy  ( -- ) copied? drop ;
: ed-cut   ( -- ) copied? if other-step new-step  remove-selection then ;
memory: pasted                           \ for a copy, as the clipboard belongs to the kernel
: (paste) ( -- text length ) clip-size dup 1 max pasted need-memory tuck swap clip@ ;
: ed-paste ( -- ) ['] (paste) catch if say-error exit then  other-step new-step ed-replace ;
