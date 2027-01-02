\ A hex editor: shows the bytes of any file as numbers and as characters, and can change them. The size of the file
\ stays the same, so nothing in it moves. Each window has one file and a process of its own.

default-words file-words internals ui-words internals gui-words internals document-words internals
part hex-words

include applications/files/hex/bytes.fs
include applications/files/hex/clipboard.fs
include applications/files/hex/find.fs
include applications/files/hex/window.fs
