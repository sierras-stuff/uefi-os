\ The commands of the editor, and what it does when the system stops.

: show-editor ( -- ) ['] editor-window show-window  ed-text to focus ;
' show-editor to other-window
' show-editor ' execute s" Editor" register

: open-text ( name length -- ) ed-mail 2 0 ['] ed-open in-editor ;
\ Without a name, returns to what is in the editor.
: edit ( "name" -- )
  file-name dup if open-text else 2drop then
  ['] forth-window in-desktop @ if drop else open-window then
  show-editor
  in-desktop @ 0= if enter-desktop then ;

: ed-reload ( -- )
  false to ed-changed
  ed-name c@ if ed-name count ed-load else 0 to ed-length new-text-loaded then ;
\ Goes back to what is in the file. If not even that works, the next use of the editor begins
\ with a new process.
: discard ( -- )
  0 0 ['] ed-reload ['] in-editor catch ?dup if
    ed-process if ed-process end-process  0 to ed-process then  throw
  then ;

: ed-rename ( name length -- )
  check-name check-writable
  2dup file-exists? abort" that file exists already"
  ed-name place-text  -1 to ed-stamp  ed-touch ;
\ Continues with the same text under another name.
: edit-as ( "name" -- ) file-name ed-mail 2 0 ['] ed-rename in-editor ;

\ The signal that the system will stop. This and what follows runs in the process.

0 value ed-answer                        \ the word for the answer, which asks again after an error
: ed-ask ( question length name? -- ) >r save-choices r> ed-answer ask-user ;
create ed-question 240 allot
: ask-to-save ( -- )
  ed-name c@ if
    s" Save the changes in " ed-question place-text
    ed-name count 200 min ed-question append-text  [char] ? ed-question append-char
    ed-question count false
  else s" Save the new text? Then it needs a name." true then ed-ask ;

: save-named ( name length -- ) dup if ed-rename else 2drop then ed-store ;
\ If it cannot be saved, the next question shows the error. Another name may help.
: ed-answered ( name length choice -- flag )
  dup if nip nip 1 = exit then drop
  ['] save-named catch if 2drop s" " true ed-ask false else true then ;
' ed-answered to ed-answer

: ed-unsaved? ( -- flag ) ed-changed  ed-name c@ ed-length or 0<> and ;
: ed-signal ( signal -- flag )
  stop-signal = ed-unsaved? and if ask-to-save false else true then ;
: ed-begin ( -- ) ed-init ['] ed-signal on-signal ;
' ed-begin to ed-start

public edit discard edit-as
