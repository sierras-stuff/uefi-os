\ Graphical user interface.
\
\ A program is a word that draws its whole interface with the words of these files. RUN-UI calls it
\ repeatedly. No state of the buttons is kept between calls: BUTTON draws one and returns true if it
\ was just clicked. See UI-DEMO in windows.fs.

default-words file-words internals
part ui-words

include ui/interface.fs
include ui/widgets.fs
include ui/fields.fs
include ui/windows.fs
include ui/menus.fs
include ui/process.fs
include ui/hosts.fs
