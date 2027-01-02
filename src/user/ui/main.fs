\ What the processes of windows and that of the desktop need. The kernel only starts some of these words there.
\
\ A window is a word that draws its whole interface with the words of these files. It runs again for each frame.
\ No state of the buttons is kept between calls: BUTTON draws one and returns true if it
\ was just clicked. applications/programming/widgets is an example.

default-words file-words internals ui-words internals
include user/ui/shapes.fs
include user/ui/widgets.fs
include user/ui/text-fields.fs
include user/ui/windows.fs
include user/ui/menus.fs
include user/ui/list-box.fs

default-words driver-words internals ui-words internals
include user/ui/canvas.fs
include user/ui/frames.fs

default-words file-words internals ui-words internals
include user/ui/folders.fs
include user/ui/file-list.fs

\ These load the program of an application.
default-words system-words internals file-words internals ui-words internals
include user/ui/places.fs
include user/ui/app-files.fs
