\ Loading, saving and running the text of the editor.

\ The desktop knows which file this window has, and whether there is something to ask before it closes. It is
\ told when one of these changes.
-2 value told-state                      \ -2 without a window, as in tests
0 value ask-signal                       \ the word for signals (signals.fs)
: ed-unnamed? ( -- flag ) ed-name c@ 0= ;
: ed-unused?  ( -- flag ) ed-unnamed? ed-length 0= and ;
: ed-unsaved? ( -- flag ) ed-changed ed-unused? 0= and ;
: tell-state ( -- )
  told-state -2 = if exit then
  ed-unused? 1 and  ed-unsaved? 2 and or  dup told-state = if drop exit then  to told-state
  ed-unsaved? if ask-signal else 0 then on-signal
  ed-name count ed-unused? shows ;
: tell-name ( -- ) told-state -2 = if exit then  -1 to told-state tell-state ;

-1 value ed-stamp                        \ FILE-STAMP of the file as last seen here

\ What is known about the old text does not fit the new one.
: new-text-loaded ( -- )
  false to ed-changed  0 ed-status c!
  forget-changes end-step select-none
  ed-cursor ed-length min to ed-cursor  set-goal show-cursor ;

: ed-init ( -- )
  max-changes change-size * 4096 / pages to changes
  max-changed-text 4096 / pages to changed-text
  clip-size 4096 / pages to pasted
  0 ed-name c!  0 to ed-length  0 ed-top !  new-text-loaded ;

: ed-load { name length | stamp text size -- }
  name length file-stamp to stamp  0 to size
  stamp -1 <> if
    name length read-file to size to text
    size ed-size > if text size free-file true abort" that file is too large to edit" then
    text size 0 count-char if text size free-file true abort" that is not a text file" then
    text ed-text size move  text size free-file
  then
  stamp to ed-stamp  size to ed-length
  name length ed-name place-text  new-text-loaded  tell-name ;

\ If the text is still right, it stays, and with it what undo can take back.
: ed-open ( name length -- )
  alone check-name
  2dup ed-name count text= if
    ed-changed if 2drop exit then
    2dup file-stamp ed-stamp = if 2drop exit then
  else
    ed-unsaved? abort" the editor has unsaved changes; save or discard them"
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
  ed-unnamed? abort" it has no name yet; use edit-as"
  ed-name count check-writable file-stamp ed-stamp <>
  abort" the file was changed elsewhere; try edit-as"
  complete-text end-step
  ed-text ed-length ed-name count write-file
  ed-name count file-stamp to ed-stamp  false to ed-changed  tell-state ;

: say-busy ( -- ) s" a command is still running" say ;
0 value ask-name                         \ a word that asks under which name to save (signals.fs)
: ed-save ( -- )
  ed-unnamed? if ask-name execute exit then
  ['] ed-store catch if say-error else s" saved" say then ;

\ Running the text, which the kernel does, as that is where its definitions have to be

: ed-contents ( -- address length ) ed-text ed-length ;
: ed-file ( -- address length ) ed-name count ;
: show-error ( offset -- ) \ moves the cursor to where the error was, if that is in the text
  dup 0 ed-length 1+ within if
    1- 0 max to ed-cursor select-none end-step set-goal show-cursor
  else drop then ;
: ed-ran ( offset -- ) dup 0< if drop s" finished" say else show-error say-error then ;
: start-text ( -- )
  ed-contents  ed-file dup 0= if 2drop s" new file" then  ['] ed-ran run-text ;
: ed-run ( -- )
  busy? if say-busy exit then
  ['] start-text catch if say-error else s" running; Ctrl-C stops it" say then ;
