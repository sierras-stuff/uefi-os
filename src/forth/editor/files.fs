\ Loading, saving and running the text of the editor.

-1 value ed-stamp                        \ FILE-STAMP of the file as last seen here

\ What is known about the old text does not fit the new one.
: new-text-loaded ( -- )
  false to ed-changed  0 ed-status c!
  forget-changes end-step select-none
  ed-cursor ed-length min to ed-cursor  set-goal show-cursor ;

\ Runs first in the process. Pages of the kernel are not there, so it needs its own.
: ed-init ( editor -- )
  >body  dup >frame to editor-frame  dup >dialog-place to dialog-place
  dup >find-field to find-field  dup >replace-field to replace-field  >line-field to line-field
  max-changes change-size * 4096 / pages to changes
  max-changed-text 4096 / pages to changed-text
  clip-size 4096 / pages to pasted
  0 ed-name c!  0 to ed-length  new-text-loaded ;

: ed-load { name length | stamp text size -- }
  name length file-stamp to stamp  0 to size
  stamp -1 <> if
    name length read-file to size to text
    size ed-size > if text size free-file true abort" that file is too large to edit" then
    text size 0 count-char if text size free-file true abort" that is not a text file" then
    text ed-text size move  text size free-file
  then
  stamp to ed-stamp  size to ed-length
  name length ed-name place-text  new-text-loaded ;

: ed-unnamed? ( -- flag ) ed-name c@ 0= ;
: ed-unused?  ( -- flag ) ed-unnamed? ed-length 0= and ;
: ed-unsaved? ( -- flag ) ed-changed ed-unused? 0= and ;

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
  ed-name count file-stamp to ed-stamp  false to ed-changed ;

\ What needs the user or another process is a job as well. The process asks for it by number,
\ and COMMANDS.FS fills in the words.
create file-jobs 0 , 0 ,
0 enum: job-open job-save-as
0 value file-editor                      \ which one has asked
: start-file-job ( n -- )
  dup 2 u< 0= abort" there is no such job"
  caller-editor to file-editor  cells file-jobs + @ job ! ;
1 0 service start-file-job
0 1 service busy?
: say-busy ( -- ) s" a command is still running" say ;
: file-job ( n -- ) busy? if drop say-busy else start-file-job then ;

: ed-save ( -- )
  ed-unnamed? if job-save-as file-job exit then
  ['] ed-store catch if say-error else s" saved" say then ;

\ Running the text. It does not become part of the program that SAVE writes, because it has its
\ own file.
\
\ It runs in the kernel, in the first task, like commands in the Forth window, as that is where
\ its definitions have to be. For that, the kernel gets a copy of the text.

: ed-contents ( -- address length ) ed-text ed-length ;
: ed-file ( -- address length ) ed-name count ;
: show-error ( offset -- ) \ moves the cursor to where the error was, if that is in the text
  dup 0 ed-length 1+ within if
    1- 0 max to ed-cursor select-none end-step set-goal show-cursor
  else drop then ;

0 value run-editor                       \ whose text runs
: in-run-editor ( i*x in out xt -- j*x ) run-editor in-editor ;
0 value run-text  0 value run-length
: fetch-text ( -- )
  0 2 ['] ed-contents in-run-editor run-editor ed-fetch to run-length to run-text ;
: ed-evaluate ( -- )
  run-text run-length evaluate
  state @ abort" the last definition is not finished" ;
: error-offset ( -- n ) error-place run-text - ;
: type-name ( -- )
  0 2 ['] ed-file in-run-editor run-editor ed-fetch 2dup type free-file ;
: ed-say ( text length -- ) run-editor ed-mail 2 0 ['] say in-run-editor ;

: ed-job ( -- )
  state @ if s" first finish the definition in the Forth window" ed-say exit then
  ." running " type-name cr
  s" running; Ctrl-C stops it" ed-say
  fetch-text
  loading @ >r true loading !
  ['] ed-evaluate catch
  r> loading !
  if
    error-offset 1 0 ['] show-error in-run-editor  0 0 ['] say-error in-run-editor
  else
    0 transcript nip if cr then s" finished" ed-say
  then
  run-text run-length free-file
  \ What was typed in the editor is not for the Forth window.
  begin passed-key 0= until ;
: runs-text? ( editor -- flag ) run-editor =  job @ ['] ed-job = and ;
\ The process asks for these two.
: ed-running? ( -- flag ) caller-editor runs-text? ;
0 1 service ed-running?
: start-text ( -- ) caller-editor to run-editor  ['] ed-job job ! ;
0 0 service start-text
: ed-run ( -- )
  busy? if say-busy else start-text then ;
