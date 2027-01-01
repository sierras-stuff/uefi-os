\ A text editor, which the process of its window loads. Each open text has a window and a process of its own, so
\ the words here only know about one text. The library documents has what concerns its file.

default-words file-words internals ui-words internals gui-words internals document-words internals
part editor-words

include applications/editor/text.fs
include applications/editor/changes.fs
include applications/editor/files.fs
include applications/editor/search.fs
include applications/editor/keys.fs
include applications/editor/dialogs.fs
include applications/editor/window.fs
