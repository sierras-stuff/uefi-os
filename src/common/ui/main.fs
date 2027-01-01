\ Graphical user interface.
\
\ A program is a word that draws its whole interface with the words of these files. RUN-UI calls it
\ repeatedly. No state of the buttons is kept between calls: BUTTON draws one and returns true if it
\ was just clicked. See UI-DEMO in windows.fs.

default-words file-words internals
part ui-words

include common/ui/interface.fs
include common/ui/widgets.fs
include common/ui/fields.fs
include common/ui/windows.fs
include common/ui/menus.fs
include common/ui/choices.fs
include common/ui/folders.fs
include common/ui/file-list.fs

\ This one looks through the wordlists.
default-words system-words internals file-words internals ui-words internals
include common/ui/places.fs
include common/ui/app-files.fs
