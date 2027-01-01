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

\ Like the clipboard, these have pages of their own. All of the text can be replaced
\ in one step, which is two changes, and more must fit.
16384 constant max-changes
structure
  cell: change-place
  cell: change-length
  cell: change-start
  cell: change-joined
end-structure change-size
4 ed-size * constant max-changed-text
0 value changes  0 value changed-text

0 value changes-done                     \ those that undo can take back
0 value changes-made                     \ the same, and those that redo can repeat

: change ( n -- change ) change-size * changes + ;

: changed-text-end ( -- n )
  changes-done if
    changes-done 1- change dup change-start @ swap change-length @ abs +
  else 0 then ;

: forget-changes ( -- ) 0 to changes-done  0 to changes-made ;

\ If the list is full, the older half goes, up to the start of a step.
: half-of-changes ( -- n )
  changes-done dup 2/ ?do
    i change change-joined @ 0= if i unloop exit then
  loop changes-done ;
: drop-changes { n | start -- }
  n changes-done = if forget-changes exit then
  n change change-start @ to start       \ so many characters go as well
  changed-text start + changed-text changed-text-end start - move
  n change changes changes-done n - change-size * move
  n negate +to changes-done
  changes-done 0 ?do start negate i change change-start +! loop ;

\ Which changes make up a step. Typing continues the last step, unless the cursor was
\ moved in between, and so does deleting.
0 enum: other-step typing-step backspace-step delete-step
other-step value last-step
false value same-step

: new-step  ( kind -- )
  dup other-step <> over last-step = and to same-step  to last-step ;
: end-step  ( -- ) other-step to last-step ;

: add-change { text length place | new -- }
  begin
    changes-done max-changes <  changed-text-end length abs + max-changed-text <= and 0=
  while half-of-changes drop-changes repeat
  changes-done change to new
  changed-text-end new change-start !  place new change-place !  length new change-length !
  same-step new change-joined !  true to same-step
  text  new change-start @ changed-text +  length abs move
  1 +to changes-done  changes-done to changes-made ;

\ These only move characters.
: put-text { text length position -- }
  position ed-at  position length + ed-at  ed-length position - move
  length +to ed-length  text position ed-at length move ;
: take-text { length position -- }
  position length + ed-at  position ed-at  ed-length position - length - move
  length negate +to ed-length ;

: ed-touch ( -- ) true to ed-changed  0 ed-status c! ;

: ed-insert ( address length -- ) \ at the cursor
  2dup ed-cursor add-change
  tuck ed-cursor put-text  +to ed-cursor  ed-touch ;
: ed-remove { start end | length -- }
  end start - to length  length 0= if exit then
  start to ed-cursor
  start ed-at length negate start add-change
  length start take-text ed-touch ;
: remove-selection ( -- ) selection ed-remove select-none ;

\ Puts text in the place of the selection.
: ed-replace ( address length -- )
  selection swap - ed-length swap - over + ed-size > if
    2drop s" the text is too long" say
  else remove-selection ed-insert then ;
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

: ed-copy  ( -- ) selected? if selection over - swap ed-at swap clip! then ;
: ed-cut   ( -- ) ed-copy  other-step new-step  remove-selection ;
0 value pasted                           \ memory for it, as the clipboard belongs to the kernel
: ed-paste ( -- ) other-step new-step  pasted dup clip-size clip@ ed-replace ;
