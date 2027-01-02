\ The graphical desktop: a menu bar, a Forth interpreter in a window, and any other
\ windows that are opened with OPEN-WINDOW or from the menu.
\
\ A process draws the desktop, and a task of its own works for that. What is entered there runs in the first
\ task, as at the text prompt, so the desktop does not have to wait for it.

default-words
part app-commands                        \ for the commands that application files have
default-words file-words internals ui-words internals
part gui-words
' app-commands >body @ constant command-list

include kernel/gui/apps.fs
include kernel/gui/menu.fs
include kernel/gui/app-windows.fs

\ These look through the wordlists, or work with processes.
system-words internals gui-words internals
include kernel/gui/completion.fs
include kernel/gui/jobs.fs
default-words file-words internals ui-words internals gui-words internals

include kernel/gui/commands.fs
include kernel/gui/desktop.fs
include kernel/gui/question.fs
include kernel/gui/stop.fs
include kernel/gui/services.fs

default-words net-words internals file-words internals ui-words internals gui-words internals
include kernel/gui/completers.fs

default-words system-words internals file-words internals ui-words internals gui-words internals
include kernel/gui/app-files.fs
include kernel/gui/background.fs

default-words system-words internals driver-words internals file-words internals ui-words internals gui-words internals
include kernel/gui/end-processes.fs
include kernel/gui/desktop-process.fs

read-applications                        \ Nothing of them is loaded yet.
' words-for-applications note-words
