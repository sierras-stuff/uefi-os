\ Loading, saving and running the text of the editor.

-1 value ed-stamp                        \ FILE-STAMP of the file as we know it

\ What we know about the old text does not fit the new one.
: new-text-loaded ( -- )
  false to ed-changed  0 ed-status c!
  forget-changes end-step select-none
  ed-cursor ed-length min to ed-cursor  set-goal show-cursor ;

: ed-load ( name length -- )
  2dup file-stamp dup -1 = if
    to ed-stamp  0 to ed-length
  else
    >r 2dup read-file
    dup ed-size > if free-file true abort" that file is too large to edit" then
    2dup 0 count-char if free-file true abort" that is not a text file" then
    2dup ed-text swap move  dup to ed-length  free-file  r> to ed-stamp
  then
  ed-name place-text  new-text-loaded ;

\ If the text is still right, it stays, and with it what undo can take back.
: ed-open ( name length -- )
  alone check-name
  2dup ed-name count text= if
    ed-changed if 2drop exit then
    2dup file-stamp ed-stamp = if 2drop exit then
  else
    ed-changed abort" the editor has unsaved changes; save or discard them"
    0 to ed-cursor
  then ed-load ;

\ LOAD joins files together, so the last line has to be complete.
create line-feed 10 c,
: complete-text ( -- )
  ed-length 0> ed-length ed-size < and if
    ed-length 1- ed-at c@ 10 <> if
      ed-cursor  ed-length to ed-cursor
      other-step new-step  line-feed 1 ed-insert  to ed-cursor
    then
  then ;

: ed-store ( -- )
  ed-name c@ 0= abort" it has no name yet; use edit-as"
  ed-name count check-writable file-stamp ed-stamp <>
  abort" the file was changed elsewhere; try edit-as"
  complete-text end-step
  ed-text ed-length ed-name count write-file
  ed-name count file-stamp to ed-stamp  false to ed-changed ;
: ed-save ( -- )
  ['] ed-store catch if say-error else s" saved" say then ;

\ Running the text. It does not become part of the program that SAVE writes,
\ because it has its own file.

: ed-evaluate ( -- )
  ed-text ed-length evaluate
  state @ abort" the last definition is not finished" ;

: show-error ( -- ) \ moves the cursor to it
  error-place ed-text - dup 0 ed-length 1+ within if
    1- 0 max to ed-cursor select-none end-step set-goal show-cursor
  else drop then ;

\ This runs in the first task, like commands in the Forth window.
: ed-job ( -- )
  state @ if s" first finish the definition in the Forth window" say exit then
  ." running " ed-name count type cr
  s" running; Ctrl-C stops it" say
  loading @ >r true loading !
  ['] ed-evaluate catch
  r> loading !
  if show-error say-error else
    0 transcript nip if cr then s" finished" say
  then
  \ What was typed in the editor is not for the Forth window.
  begin passed-key 0= until ;
\ The text must not change meanwhile.
: ed-running? ( -- flag ) job @ ['] ed-job = ;
: ed-run ( -- )
  busy? if s" a command is still running" say else ['] ed-job job ! then ;
