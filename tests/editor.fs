\ The editor. ED-KEY gets the keys, so that no window is needed.
new
look-inside
: keys over + swap ?do i c@ ed-key loop ;

\ Typing and deleting. The text is what was typed, without the gap that the editor
\ keeps at the cursor.
s" notes" ed-open
s" : two" keys key-enter ed-key s" 2 ;" keys
T{ ed-lines ed-cursor ed-changed -> 2 9 true }T
key-up ed-key key-home ed-key char X ed-key key-delete ed-key
T{ ed-text ed-length s" X two" text= ed-text 5 s" X two" text= -> false true }T
key-backspace ed-key char : ed-key

\ Moving over a short line keeps the column.
key-end ed-key key-down ed-key
T{ cursor-line cursor-column -> 1 3 }T
key-up ed-key
T{ cursor-line cursor-column -> 0 5 }T

\ Another file cannot replace unsaved text. After saving, the text can be run.
s" other" ed-open
\ expect: error: the editor has unsaved changes; save or discard them
ed-store
T{ ed-changed s" notes" read-file 2dup + 1- c@ -rot free-file -> false 10 }T
T{ ed-evaluate two -> 2 }T

\ Neither the editor nor SAVE may overwrite what the other wrote.
new
load notes
look-inside
key-end ed-key char ! ed-key ed-store
: three 3 ;
save
\ expect: error: that file was changed elsewhere; use another name
save notes2
char ! ed-key
s" from elsewhere" s" notes" write-file
ed-store
\ expect: error: the file was changed elsewhere; try edit-as
discard
T{ ed-text ed-length s" from elsewhere" text= ed-changed -> true false }T

\ An error moves the cursor to its place in the text.
key-end ed-key key-enter ed-key s" 1 drop missing 2" keys
ed-evaluate
\ expect: error: from is not defined
show-error
T{ cursor-line cursor-column -> 0 4 }T

\ Stopping is possible only the second time if something is not saved.
: unsaved ;
shutdown
\ expect: Not saved yet:
\ expect:   what you defined at the prompt (use save, or new to drop it)
\ expect:   the text in the editor, notes
discard
new
look-inside
T{ program-changed? ed-changed may-stop? -> false false true }T

delete notes
delete notes2
