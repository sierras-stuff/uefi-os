\ What the processes of applications and that of the desktop need for their windows. The kernel only starts some of these words
\ there.

default-words file-words internals ui-words internals
include user/ui/folders.fs
include user/ui/file-list.fs

\ These load the program of an application.
default-words system-words internals file-words internals ui-words internals
include user/ui/places.fs
include user/ui/app-files.fs
