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
0 value ed-edits                         \ changes made so far

\ Like the clipboard, these have pages of their own. All of the text can be replaced
\ in one step, which is two changes, and more must fit.
16384 constant max-changes
4 ed-size * constant max-changed-text
max-changes 4 cells * 4096 / pages constant changes
max-changed-text 4096 / pages constant changed-text

0 value changes-done                     \ those that undo can take back
0 value changes-made                     \ the same, and those that redo can repeat

: change         ( n -- change ) 4 cells * changes + ;
: change-place   ( change -- address ) ;
: change-length  ( change -- address ) cell+ ;
: change-start   ( change -- address ) 2 cells + ;
: change-joined  ( change -- address ) 3 cells + ;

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
: drop-changes ( n -- )
  dup changes-done = if drop forget-changes exit then
  dup change change-start @              \ n characters
  changed-text over + changed-text changed-text-end 3 pick - move
  over change changes changes-done 4 pick - 4 cells * move
  swap negate +to changes-done
  changes-done 0 ?do dup negate i change change-start +! loop drop ;

\ Which changes make up a step. Typing continues the last step, unless the cursor was
\ moved in between, and so does deleting.
0 constant other-step  1 constant typing-step
2 constant backspace-step  3 constant delete-step
other-step value last-step
false value same-step

: new-step  ( kind -- )
  dup other-step <> over last-step = and to same-step  to last-step ;
: end-step  ( -- ) other-step to last-step ;

: add-change ( address length place -- )
  begin
    changes-done max-changes <
    changed-text-end 3 pick abs + max-changed-text <= and 0=
  while half-of-changes drop-changes repeat
  changed-text-end changes-done change   \ address length place start change
  tuck change-start !  tuck change-place !
  same-step over change-joined !  true to same-step
  2dup change-length !
  change-start @ changed-text + swap abs move
  1 +to changes-done  changes-done to changes-made ;

\ These only move characters.
: put-text  ( address length position -- )
  >r  r@ ed-at  over r@ + ed-at  ed-length r@ - move
  dup +to ed-length  r> ed-at swap move ;
: take-text ( length position -- )
  >r  dup r@ + ed-at  r@ ed-at  ed-length r> - 3 pick - move
  negate +to ed-length ;

: ed-touch ( -- ) true to ed-changed  1 +to ed-edits  0 ed-status c! ;

: ed-insert ( address length -- ) \ at the cursor
  2dup ed-cursor add-change
  tuck ed-cursor put-text  +to ed-cursor  ed-touch ;
: ed-remove ( start end -- )
  over - swap  over 0= if 2drop exit then
  dup to ed-cursor                       \ length start
  dup ed-at  2 pick negate  2 pick add-change
  take-text ed-touch ;
: remove-selection ( -- ) selection ed-remove select-none ;

\ Puts text in the place of the selection.
: ed-replace ( address length -- )
  selection swap - ed-length swap - over + ed-size > if
    2drop s" the text is too long" say
  else remove-selection ed-insert then ;
create typed-char 1 allot
: ed-type ( char -- ) typed-char c!  typed-char 1 ed-replace ;

\ Undo and redo

: repeat-change ( change backwards? -- )
  over change-length @  swap if negate then
  swap dup change-place @ to ed-cursor   \ length change
  over 0< if drop negate ed-cursor take-text else
    change-start @ changed-text +  over ed-cursor put-text
    +to ed-cursor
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
: ed-paste ( -- ) other-step new-step  clipboard clip-length ed-replace ;
