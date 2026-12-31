\ The commands of the editor, and closing its windows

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
: open-file ( name length -- ) open-text show-editor ;
: new-text ( -- ) unused-editor show-text ;
' new-text ' execute s" Editor" register
' open-file s" Editor" opens-with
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
  editor editor-process @ runs-text-of?  unsaved? busy? and or if 0 0 ['] say-busy editor in-editor exit then
  unsaved? if editor to closing  ['] close-job job ! exit then
  editor end-editor  true to closed ;    \ RUN-APP does the rest
' ask-or-close to close-editor

\ For looking at an editor from the prompt: from now on, only the first one is used, and its words
\ run in the kernel. ED-APART ends that.
: ed-here  ( -- )
  false to ed-separate  ['] editor-1 dup to current-editor  ed-init ;
: ed-apart ( -- ) true to ed-separate  0 next-text to current-editor ;

' offer-files 1 completes edit   ' offer-files 1 completes edit-as

export edit discard edit-as
