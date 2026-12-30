\ The commands of the editor, and closing its windows

\ Finding an editor. One whose process is broken never counts.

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

\ Opens a file in an editor of its own, unless one has it already.
: open-in ( name length editor -- )
  >r r@ ed-mail 2 0 ['] ed-open r> in-editor ;
: open-text ( name length -- )
  ed-separate 0= if ed-open exit then
  check-name { name length | editor process }
  name length named-editor ?dup 0= if unused-editor then to editor
  editor editor-process @ to process
  name length editor ['] open-in catch ?dup if
    process 0= if editor end-editor then throw      \ a new one is not needed then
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

\ Goes back to what is in the file. If not even that works, the window gets a new process.
: discard ( -- )
  used-editor >r  0 0 ['] ed-reload r@ ['] in-editor catch
  dup if r@ end-editor  r@ to current-editor then  r> drop throw ;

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

\ For looking at an editor from the prompt: from now on, only the first one is used, and its words
\ run in the kernel. ED-APART ends that.
: ed-here  ( -- )
  false to ed-separate  ['] editor-1 dup to current-editor  dup to run-editor  ed-init ;
: ed-apart ( -- ) true to ed-separate  0 next-text to current-editor ;

export edit discard edit-as
