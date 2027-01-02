\ The contents of the editor, for its file (libraries/documents) and for running them

: ed-empty? ( -- flag ) ed-length 0= ;
\ What is known about the old text does not fit the new one.
: new-text-loaded ( -- )
  forget-changes end-step select-none  0 to rows-for
  ed-cursor ed-length min to ed-cursor  set-goal show-cursor ;
: ed-take { text size same? -- }
  text size 0 count-char abort" that is not a text file"
  size 1+ ed-memory need-memory drop
  text ed-text size move  size to ed-length
  same? 0= if 0 to ed-cursor then  new-text-loaded ;

\ LOAD joins files together, so the last line has to be complete.
create line-feed 10 c,
: complete-text ( -- )
  ed-length if
    ed-length 1- ed-at c@ 10 <> if
      ed-cursor  ed-length to ed-cursor
      other-step new-step  line-feed 1 ed-insert  to ed-cursor
    then
  then ;

: ed-contents ( -- address length ) ed-text ed-length ;
: ed-for-file ( -- address length ) complete-text end-step ed-contents ;

: ed-init ( -- )
  1 ed-memory need-memory drop  1 changed-memory need-memory drop  1 changes need-memory drop  row-size rows need-memory drop
  s" Editor" ['] ed-take ['] ed-for-file ['] ed-empty? document-kind  doc-init
  0 to ed-length  0 ed-top !  new-text-loaded ;

\ Running the text, which the kernel does, as that is where its definitions have to be

: ed-file ( -- address length ) doc-name count ;
: show-error ( offset -- ) \ moves the cursor to where the error was, if that is in the text
  dup 0 ed-length 1+ within if
    1- 0 max to ed-cursor select-none end-step set-goal show-cursor
  else drop then ;
: ed-ran ( offset -- ) dup 0< if drop s" finished" say else show-error say-error then ;
: start-text ( -- )
  ed-contents  ed-file dup 0= if 2drop s" new file" then  ['] ed-ran run-text ;
: ed-run ( -- )
  busy? if say-busy exit then
  ['] start-text catch if say-error else s" the text is running; Ctrl-C stops the text" say then ;
