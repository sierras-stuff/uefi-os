\ The commands of the editor, and those that turn the computer off, because they have
\ to know about unsaved changes.

: show-editor ( -- )
  ed-name c@ if ['] editor-window show-window  ed-text to focus then ;
' show-editor to other-window

\ Without a name, returns to the file that is in the editor.
: edit ( "name" -- )
  file-name dup if ed-open else
    2drop ed-name c@ 0= abort" which file? type edit and its name"
  then
  ['] forth-window in-desktop @ if drop else open-window then
  show-editor
  in-desktop @ 0= if enter-desktop then ;

: discard ( -- ) \ goes back to what is in the file
  alone ed-name c@ 0= abort" there is nothing in the editor"
  false to ed-changed ed-name count ed-load ;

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
  ed-changed if ."   the text in the editor, " ed-name count type cr then
  ." Repeat the command to lose this and go on." cr
  false ;

: shutdown ( -- ) may-stop? if (shutdown) then ;
: reboot   ( -- ) may-stop? if (reboot) then ;

public edit discard edit-as shutdown reboot

forth
