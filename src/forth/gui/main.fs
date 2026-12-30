\ The graphical desktop: a menu bar, a Forth interpreter in a window, and any other
\ windows that are opened with OPEN-WINDOW or from the menu.
\
\ A task of its own draws the desktop. What is entered there runs in the first
\ task, as at the text prompt, so the desktop does not have to wait for it.

default-words file-words internals ui-words internals
part gui-words

include gui/apps.fs
include gui/menu.fs
include gui/forth-window.fs
include gui/file-list.fs
include gui/dialog.fs
include gui/desktop.fs
include gui/stop.fs
