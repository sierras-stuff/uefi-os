\ The commands of the editor, and what it does when its window or the system closes.

\ Finding an editor. One whose process is broken is not the right one for anything.

: editor-is? { word editor -- flag } \ what this word returns there
  editor editor-process @ 0= if false exit then
  0 1 word editor ['] in-editor catch if 2drop 2drop false then ;
: free-editor ( -- editor )
  max-editors 0 do
    i nth-editor  dup editor-process @ 0= if unloop exit then drop
  loop true abort" too many texts are open; close one" ;
\ An empty text without a name, or a new one
: unused-editor ( -- editor )
  max-editors 0 do
    ['] ed-unused? i nth-editor editor-is? if i nth-editor unloop exit then
  loop free-editor ;

: ed-named? ( name length -- flag ) ed-name count text= ;
: named? { name length editor -- flag }
  editor editor-process @ 0= if false exit then
  name length editor ed-mail 2 1 ['] ed-named? editor in-editor ;
: named-editor { name length -- editor | 0 }
  max-editors 0 do
    name length i nth-editor ['] named? catch if drop 2drop false then
    if i nth-editor exit then
  loop 0 ;

: end-editor ( editor -- )
  alone dup editor-process dup @ dup if end-process else drop then  0 swap !
  current-editor = if 0 next-text to current-editor then ;

\ Opens a file in an editor of its own, unless one has it already.
: open-in ( name length editor -- )
  >r r@ ed-mail 2 0 ['] ed-open r> in-editor ;
: open-text ( name length -- )
  ed-separate 0= if ed-open exit then
  { name length | editor process }
  name length named-editor ?dup 0= if unused-editor then to editor
  editor editor-process @ to process
  name length editor ['] open-in catch ?dup if
    process 0= if editor end-editor then throw      \ a new one is of no use then
  then editor to current-editor ;

: used-editor ( -- editor )
  current-editor dup 0= abort" no text is open" ;
: show-editor ( -- )
  current-editor ?dup 0= if unused-editor then show-text ;
: new-text ( -- ) unused-editor show-text ;
' new-text to new-text-word
' new-text ' execute s" Editor" register
: show-first-text ( -- ) 0 next-text ?dup 0= if unused-editor then show-text ;
' show-first-text to other-window

\ Without a name, returns to the last text, or begins one.
: edit ( "name" -- )
  file-name dup if open-text else 2drop then
  ['] forth-window in-desktop @ if drop else open-window then
  show-editor
  in-desktop @ 0= if enter-desktop then ;

: ed-reload ( -- )
  false to ed-changed
  ed-unnamed? if 0 to ed-length new-text-loaded else ed-name count ed-load then ;
\ Goes back to what is in the file. If not even that works, the window gets a new process.
: discard ( -- )
  used-editor >r  0 0 ['] ed-reload r@ ['] in-editor catch
  dup if r@ end-editor  r@ to current-editor then  r> drop throw ;

: ed-rename ( name length -- )
  check-name check-writable
  2dup file-exists? abort" that file exists already"
  ed-name place-text  -1 to ed-stamp  ed-touch ;
\ Continues with the same text under another name.
: edit-as ( "name" -- )
  file-name used-editor >r  r@ ed-mail 2 0 ['] ed-rename r> in-editor ;

\ Closing a window. If there is something to ask, the first task has to do it, because the
\ desktop draws the question.

0 value closing
: close-text ( editor -- ) dup end-editor close-window ;
: close-job ( -- )
  close-signal closing editor-process @ ask-process if closing close-text then ;
: ask-or-close { editor | unsaved? -- }
  \ If it cannot even say whether it has changes, there is nothing to save.
  ['] ed-unsaved? editor editor-is? to unsaved?
  editor runs-text?  unsaved? busy? and or if 0 0 ['] say-busy editor in-editor exit then
  unsaved? if editor to closing  ['] close-job job ! exit then
  editor end-editor  true to closed ;    \ RUN-APP does the rest
' ask-or-close to close-editor

\ Signals: the system will stop, or the window will close. This and what follows runs in the process.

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

\ Opening and saving with a dialog. These are jobs, as the first task has to wait for the answer.
\ After an error, they ask again.

: open-job ( -- )
  s" Open which file?"
  begin
    s" Open|Cancel" true ask if 2drop exit then
    ['] open-text catch dup -28 = if throw then
  while 2drop s" " repeat show-editor ;
' open-job job-open cells file-jobs + !

: save-in ( name length -- ) \ in the editor that has asked
  dup 0= abort" a file needs a name"
  file-editor ed-mail 2 0 ['] save-named file-editor in-editor ;
: save-as-job ( -- )
  s" Save it under which name?"
  begin
    s" Save|Cancel" true ask if 2drop exit then
    ['] save-in catch dup -28 = if throw then
  while 2drop s" " repeat
  s" saved" file-editor ed-mail 2 0 ['] say file-editor in-editor ;
' save-as-job job-save-as cells file-jobs + !

\ For looking at an editor from the prompt: from now on, there is only the first one, and it
\ is in the kernel. ED-APART ends that.
: ed-here  ( -- )
  false to ed-separate  ['] editor-1 dup to current-editor  dup to run-editor  ed-init ;
: ed-apart ( -- ) true to ed-separate  0 next-text to current-editor ;

public edit discard edit-as
