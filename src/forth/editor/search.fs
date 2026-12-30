\ Finding text. Capital and small letters count as the same, as they do in Forth. A match
\ becomes the selection, so it can be seen, copied and replaced.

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

\ The dialogs. They stay open while the text is used.

0 constant no-dialog  1 constant find-dialog  2 constant replace-dialog  3 constant line-dialog
no-dialog value ed-dialog                \ the open one
624 constant ed-dialog-width
: open-ed-dialog ( n -- )
  ed-dialog no-dialog = if               \ at the upper right, so that most of the text is visible
    editor-frame window-x @ editor-frame window-width @ + ed-dialog-width - 40 - dialog-place window-x !
    editor-frame window-y @ text-y + 40 + dialog-place window-y !
    ed-dialog-width dialog-place window-width !
  then to ed-dialog ;
: close-ed-dialog ( -- ) no-dialog to ed-dialog  editor-frame to focus ;

\ What is selected is probably what to look for, if it is short.
false value find-fresh                   \ typing replaces what is in the field
: start-search ( dialog -- )
  open-ed-dialog  end-step
  selection over - swap ed-at swap       \ text length
  dup 1 find-size 1+ within if
    2dup 10 count-char 0= if 2dup find-field set-field then
  then 2drop
  selection drop to find-from  true to find-fresh
  find-field to focus ;
: start-finding ( -- ) find-dialog start-search ;

\ Replacing

: found-selected? ( -- flag )
  selection over - sought nip =  sought nip 0<> and  swap match? and ;
: replace-next ( -- ) \ the match that is selected, and goes to the next one
  found-selected? if
    other-step new-step  replace-field field-text ed-replace  end-step
  then find-next ;

\ Replacing all of them builds the new text elsewhere, from the first match to the end of the
\ last one. Then that takes the place of the old one. So the rest of the text is moved only once,
\ and it is one step for undo.
0 value built  0 value built-length
0 value replaced-count
: build ( text length -- ) \ counts on when there is no more room
  built-length over + ed-size > if nip else
    tuck built built-length + swap move then
  +to built-length ;
: build-until ( position match -- position ) \ copies up to it, and adds the new text
  2dup over - swap ed-at swap build  nip
  replace-field field-text build  1 +to replaced-count  sought nip + ;
: replace-all ( -- )
  0 to built-length  0 to replaced-count  end-step
  sought nip 0= if s" there is nothing to look for" say exit then
  0 match-after dup 0< if drop s" not found" say exit then
  ed-size 4096 / pages to built
  dup begin                              \ start position
    dup match-after dup 0< 0=
  while build-until repeat drop          \ start end
  2dup swap - ed-length swap - built-length + ed-size > if
    2drop s" the text would be too long" say
  else
    to ed-cursor to ed-mark
    other-step new-step  built built-length ed-replace  end-step
    select-none set-goal show-cursor
    s" replaced " ed-status place-text  replaced-count n>text ed-status append-text
  then
  built ed-size 4096 / free-pages ;

\ Going to a line

: typed-line ( -- n ) \ other characters than digits do not count
  0 line-field field-text over + swap ?do
    i c@ [char] 0 - dup 10 u< if swap 10 * + ed-size min else drop then
  loop ;
: go-to-line ( -- )
  typed-line 1- 0 max ed-lines 1- min 0 cursor-to
  end-step select-none set-goal show-cursor close-ed-dialog ;
