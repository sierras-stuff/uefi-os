\ What an editor does when its window or the system closes, and names of its file

: ed-reload ( -- )
  false to ed-changed
  ed-unnamed? if 0 to ed-length new-text-loaded else ed-name count ed-load then ;

: ed-rename ( name length -- )
  check-name check-writable
  2dup file-exists? abort" that file exists already"
  ed-name place-text  -1 to ed-stamp  ed-touch ;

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
: ed-begin ( editor -- ) ed-init ['] ed-signal on-signal ;
' ed-begin to ed-start
