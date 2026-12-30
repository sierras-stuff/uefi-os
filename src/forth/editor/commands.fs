\ The commands of the editor, and those that turn the computer off, because they have
\ to know about unsaved changes.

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

\ Turning off. The first time, warn about work that would be lost.

-1 value warned                          \ the state of the work at that time
: edited ( -- edits changed? ) ed-edits ed-changed ;
\ Asks the editor, if there is one.
: ed-work ( -- edits changed? )
  ed-separate ed-process 0= and if 0 false else 0 2 ['] edited in-editor then ;
: ed-unsaved? ( -- flag ) ed-work nip ;
: ed-named? ( -- flag ) ed-name c@ 0<> ;
: work-state ( -- n ) program-text nip 32 lshift ed-work drop + ;

: may-stop? ( -- flag )
  program-changed? ed-unsaved? or 0= if true exit then
  work-state warned = if true exit then
  work-state to warned
  cr ." Not saved yet:" cr
  program-changed? if
    ."   what you defined at the prompt (use save, or new to drop it)" cr
  then
  ed-unsaved? if ."   the text in the editor, "
    0 1 ['] ed-named? in-editor if type-name else ." which has no name" then cr
  then
  ." Repeat the command to lose this and go on." cr
  false ;

: shutdown ( -- ) may-stop? if (shutdown) then ;
: reboot   ( -- ) may-stop? if (reboot) then ;

\ On the menu, they are commands like any other, so the Forth window shows the warning.
' reboot s" Restart" system-command
' shutdown s" Shut down" system-command

public edit discard edit-as shutdown reboot

