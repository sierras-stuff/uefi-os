\ What applications have in common that open a file, change it and save it, such as the editor. Each window has one
\ document and a process of its own.
\
\ The application says with DOCUMENT-KIND how it gets the contents. The library knows the file, and asks the user
\ before something is lost.

default-words file-words internals ui-words internals gui-words internals
part document-words

include libraries/documents/files.fs
include libraries/documents/questions.fs
