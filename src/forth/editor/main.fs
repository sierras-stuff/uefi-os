\ A text editor. Each file that is open has a window and a process of its own, with its own
\ copy of the variables here. So most words of the editor only know about one text.

default-words file-words internals ui-words internals gui-words internals
part editor-words

include editor/text.fs
include editor/process.fs
include editor/changes.fs
include editor/files.fs
include editor/search.fs
include editor/keys.fs
include editor/dialogs.fs
include editor/window.fs
include editor/commands.fs
