\ What a document asks the user: whether to save it before its window or the system closes, and names of files

19 constant key-save  15 constant key-open     \ Ctrl-S and Ctrl-O

\ Signals: the system will stop, or the window will close.

0 value doc-answer                       \ the word for the answer, which asks again after an error
: doc-ask ( question length name? -- ) >r save-choices r> doc-answer ask-user ;
create doc-question 240 allot
: ask-to-save ( -- )
  doc-unnamed? 0= if
    s" Save the changes in " doc-question place-text
    doc-name count 200 min doc-question append-text  [char] ? doc-question append-char
    doc-question count false
  else s" Save the new file? Then it needs a name." true then doc-ask ;

: save-named ( name length -- ) dup if doc-rename else 2drop then doc-store ;
\ If it cannot be saved, the next question shows the error. Another name may help.
: doc-answered ( name length choice -- flag )
  dup if nip nip 1 = exit then drop
  ['] save-named catch if 2drop s" " true doc-ask false else true then ;
' doc-answered to doc-answer

: doc-signal ( signal -- flag )
  dup stop-signal = swap close-signal = or  doc-unsaved? and if ask-to-save false else true then ;
' doc-signal to ask-signal

\ Opening and saving with a dialog. After an error, it comes again, and an empty question shows the error.

: doc-named? ( name length -- flag ) doc-name count text= ;
: open-other { name length -- } \ here, or in another window
  name length doc-named? if name length doc-open exit then
  doc-unused? if name length shown-elsewhere? 0= if name length doc-open exit then then
  name length doc-title count open-with ;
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
' name-dialog-here to ask-name

\ The word that prepares the window calls this.
: begin-document ( window -- )
  \ Each window is a little higher and further left than the one before.
  window-number -20 * dup 2 pick window-x +!  swap window-y +!
  -1 to told-state  tell-state ;

export key-save key-open open-dialog-here name-dialog-here begin-document
