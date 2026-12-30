\ Finding text. Capital and small letters count as the same, as they do in Forth. A match
\ becomes the selection, so it can be seen, copied and replaced.

60 field: find-field
: sought ( -- text length ) find-field field-text ;
: match? ( position -- flag ) ed-at sought nip  sought text= ;
: match-end ( -- n ) \ no match can start here or later
  ed-length sought nip - 1+ 0 max ;

: first-match ( from to -- position | -1 )
  swap ?do i match? if i unloop exit then loop -1 ;
: match-after ( position -- position | -1 ) \ or there
  match-end tuck min swap first-match ;
: match-before ( position -- position | -1 )
  match-end min
  begin dup while 1- dup match? if exit then repeat drop -1 ;

: select-match ( position -- )
  end-step  dup to ed-mark  sought nip + to ed-cursor  set-goal show-cursor ;
0 value find-from                        \ where typing in the field starts to search
: show-match ( position | -1 -- )
  dup 0< if drop s" not found" say else select-match then ;

\ At the end of the text, these go on from the other end, and say so. A match that is
\ selected is not found again.
: find-next ( -- )
  sought nip 0= if exit then  0 ed-status c!
  selection over <> 1 and +
  match-after dup 0< if drop
    0 match-after dup 0< 0= if s" went on from the start" say then
  then show-match  selection drop to find-from ;
: find-previous ( -- )
  sought nip 0= if exit then  0 ed-status c!
  selection drop match-before dup 0< if drop
    match-end match-before dup 0< 0= if s" went on from the end" say then
  then show-match  selection drop to find-from ;

\ While the text to find is typed, each character searches again from the same place, so a
\ longer text can still match where the shorter one did.
: find-again ( -- )
  0 ed-status c!  sought nip 0= if
    find-from ed-length min to ed-cursor  select-none show-cursor exit then
  find-from match-after dup 0< if drop 0 match-after then show-match ;

: sought-stamp ( -- n ) sought dup >r checksum r> xor ;
: find-typed ( key -- ) \ moving the cursor in the field changes nothing
  sought-stamp swap  find-field to field edit-field
  sought-stamp <> if find-again then ;

\ Goes to the field. What is selected is probably what to look for, if it is short.
false value find-fresh                   \ typing replaces what is in the field
: start-finding ( -- )
  selection over - swap ed-at swap       \ text length
  dup 1 61 within if
    2dup 10 count-char 0= if 2dup find-field set-field then
  then 2drop
  selection drop to find-from  true to find-fresh
  find-field to focus ;
