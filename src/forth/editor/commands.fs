\ The commands of the editor, and those that turn the computer off, because they have
\ to know about unsaved changes.

: show-editor ( -- ) ['] editor-window show-window  ed-text to focus ;
' show-editor to other-window
' show-editor ' execute s" Editor" register

\ Without a name, returns to what is in the editor.
: edit ( "name" -- )
  file-name dup if ed-open else 2drop then
  ['] forth-window in-desktop @ if drop else open-window then
  show-editor
  in-desktop @ 0= if enter-desktop then ;

: discard ( -- ) \ goes back to what is in the file
  alone false to ed-changed
  ed-name c@ if ed-name count ed-load else 0 to ed-length new-text-loaded then ;

: edit-as ( "name" -- ) \ continues with the same text under another name
  alone file-name check-name check-writable
  2dup file-exists? abort" that file exists already"
  ed-name place-text  -1 to ed-stamp  ed-touch ;

\ Turning off. The first time, warn about work that would be lost.

-1 value warned                          \ the state of the work at that time
: work-state ( -- n ) program-text nip 32 lshift ed-edits + ;

: may-stop? ( -- flag )
  program-changed? ed-changed or 0= if true exit then
  work-state warned = if true exit then
  work-state to warned
  cr ." Not saved yet:" cr
  program-changed? if
    ."   what you defined at the prompt (use save, or new to drop it)" cr
  then
  ed-changed if ."   the text in the editor, "
    ed-name c@ if ed-name count type else ." which has no name" then cr
  then
  ." Repeat the command to lose this and go on." cr
  false ;

: shutdown ( -- ) may-stop? if (shutdown) then ;
: reboot   ( -- ) may-stop? if (reboot) then ;

\ On the menu, they are commands like any other, so the Forth window shows the warning.
' reboot s" Restart" system-command
' shutdown s" Shut down" system-command

public edit discard edit-as shutdown reboot

