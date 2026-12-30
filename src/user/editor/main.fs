\ A text editor. Each file that is open has a window and a process of its own, with its own
\ copy of the variables here. So most words of the editor only know about one text.

default-words file-words internals ui-words internals gui-words internals
part editor-words

include user/editor/text.fs
include kernel/editor/process.fs
include user/editor/changes.fs
include kernel/editor/jobs.fs
include user/editor/files.fs
include kernel/editor/run.fs
include user/editor/search.fs
include kernel/editor/focus.fs
include user/editor/keys.fs
include user/editor/dialogs.fs
include user/editor/window.fs
include kernel/editor/windows.fs
include user/editor/signals.fs
include kernel/editor/commands.fs
