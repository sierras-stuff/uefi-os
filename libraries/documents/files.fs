\ The file of a document: opening, saving, and what the desktop knows about it

create doc-name max-path 1+ allot  0 doc-name c!
create doc-status 65 allot  0 doc-status c!   \ a message, until the next change
false value doc-changed                  \ differs from the file
-1 value doc-stamp                       \ FILE-STAMP of the file as last seen here

: say ( text length -- ) 64 min doc-status place-text ;
: say-error ( -- ) last-error say ;
: say-busy  ( -- ) s" a command is still running" say ;
: doc-touch ( -- ) true to doc-changed  0 doc-status c! ;    \ The contents have changed.

\ What the application does itself. TAKE-WORD gets the contents of a file, which it has to copy, and whether the file is
\ the same as before. It can refuse them with an error before it has changed anything.
create doc-title 25 allot                \ of the application, as in the menu
0 value take-word                        \ text length same? --
0 value contents-word                    \ -- text length, for the file
0 value empty-word                       \ -- flag
true value new-files?                    \ whether it can begin a file that does not exist
: document-kind ( title length take contents empty? -- )
  to empty-word to contents-word to take-word  24 min doc-title place-text ;

\ The desktop knows which file this window has, and whether there is something to ask before it closes. It is
\ told when one of these changes.
-2 value told-state                      \ -2 without a window, as in tests
0 value ask-signal                       \ the word for signals (questions.fs)
: doc-unnamed? ( -- flag ) doc-name c@ 0= ;
: doc-unused?  ( -- flag ) doc-unnamed? if empty-word execute else false then ;
: doc-unsaved? ( -- flag ) doc-changed doc-unused? 0= and ;
: tell-state ( -- )
  told-state -2 = if exit then
  doc-unused? 1 and  doc-unsaved? 2 and or  dup told-state = if drop exit then  to told-state
  doc-unsaved? if ask-signal else 0 then on-signal
  doc-name count doc-unused? shows ;
: tell-name ( -- ) told-state -2 = if exit then  -1 to told-state tell-state ;

: doc-init ( -- ) 0 doc-name c!  false to doc-changed  0 doc-status c!  -1 to doc-stamp ;

: take-file { name length same? | text size -- }
  name length read-file to size to text
  text size same? take-word catch  text size free-file  dup if >r 2drop drop r> throw then drop ;
: doc-load { name length | stamp same? -- }
  name length doc-name count text= to same?
  name length file-stamp to stamp
  stamp -1 = if
    new-files? 0= abort" there is no file of that name"  s" " same? take-word execute
  else name length same? take-file then
  stamp to doc-stamp  name length doc-name place-text
  false to doc-changed  0 doc-status c!  tell-name ;

\ If the contents are still right, they stay, and with them what undo can take back.
: doc-open ( name length -- )
  alone check-name
  2dup doc-name count text= if
    doc-changed if 2drop exit then
    2dup file-stamp doc-stamp = if 2drop exit then
  else
    doc-unsaved? abort" there are unsaved changes; save or discard them"
  then doc-load ;
: doc-reload ( -- ) \ without the changes
  doc-unnamed? if s" " true take-word execute  false to doc-changed  0 doc-status c!  tell-name
  else doc-name count doc-load then ;

: doc-store ( -- )
  doc-unnamed? abort" the file has no name yet"
  doc-name count check-writable file-stamp doc-stamp <>
  abort" the file was changed elsewhere; save it under another name"
  contents-word execute doc-name count write-file
  doc-name count file-stamp to doc-stamp  false to doc-changed  tell-state ;
0 value ask-name                         \ a word that asks under which name to save (questions.fs)
: doc-save ( -- )
  doc-unnamed? if ask-name execute exit then
  ['] doc-store catch if say-error else s" saved" say then ;

: doc-rename ( name length -- ) \ The next save makes a new file.
  check-name check-writable
  2dup file-exists? abort" that file exists already"
  doc-name place-text  -1 to doc-stamp  doc-touch  tell-name ;

export doc-name doc-status doc-changed say say-error say-busy doc-touch document-kind new-files?
export tell-state doc-init doc-open doc-reload doc-save doc-rename
