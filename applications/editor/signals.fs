\ What an editor does when its window or the system closes, and names of its file

: ed-reload ( -- )
  false to ed-changed
  ed-unnamed? if 0 to ed-length new-text-loaded tell-name else ed-name count ed-load then ;

: ed-rename ( name length -- )
  check-name check-writable
  2dup file-exists? abort" that file exists already"
  ed-name place-text  -1 to ed-stamp  ed-touch  tell-name ;

\ Signals: the system will stop, or the window will close.

0 value ed-answer                        \ the word for the answer, which asks again after an error
: ed-ask ( question length name? -- ) >r save-choices r> ed-answer ask-user ;
create ed-question 240 allot
: ask-to-save ( -- )
  ed-unnamed? 0= if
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

: ed-signal ( signal -- flag )
  dup stop-signal = swap close-signal = or  ed-unsaved? and if ask-to-save false else true then ;
' ed-signal to ask-signal

\ Opening and saving with a dialog. After an error, it comes again, and an empty question shows the error.

: ed-named? ( name length -- flag ) ed-name count text= ;
: open-other { name length -- } \ here, or in another window
  name length ed-named? if name length ed-open exit then
  ed-unused? if name length shown-elsewhere? 0= if name length ed-open exit then then
  name length s" Editor" open-with ;
0 value open-answer  0 value name-answer               \ words for the answers
: ask-which  ( question length -- ) s" Open|Cancel" true open-answer ask-user ;
: ask-new-name ( question length -- ) s" Save|Cancel" true name-answer ask-user ;
: open-answered ( name length choice -- flag )
  if 2drop true exit then
  ['] open-other catch if 2drop s" " ask-which then true ;
' open-answered to open-answer
: save-under ( name length -- ) dup 0= abort" a file needs a name"  save-named ;
: name-answered ( name length choice -- flag )
  if 2drop true exit then
  ['] save-under catch if 2drop s" " ask-new-name else s" saved" say then true ;
' name-answered to name-answer

\ Another command may be running, and then nobody can be asked.
: try-question ( question length xt -- )
  busy? if 2drop drop say-busy exit then  catch if 2drop say-error then ;
: open-dialog-here ( -- ) s" Open which file?" ['] ask-which try-question ;
: name-dialog-here ( -- ) s" Save it under which name?" ['] ask-new-name try-question ;
' open-dialog-here to ask-file  ' name-dialog-here to ask-name

\ ---- What the application file names

: show-editor ( -- )
  ed-init  -1 to told-state  tell-state
  \ Each window is a little higher and further left than the one before.
  window-number -20 * dup editor-frame window-x +!  editor-frame window-y +!
  editor-frame copies-at  ['] draw-editor draw-with  editor-frame to focus ;
: open-text ( name length -- ) ed-open  editor-frame to focus ;

export show-editor open-text ed-rename ed-reload
