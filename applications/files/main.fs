\ The file explorer: a window with the files of all disks. The list is in common/ui/file-list.fs.
\
\ The window has a process of its own. What it needs from the kernel are the services for all applications
\ (kernel/gui/services.fs).

default-words file-words internals ui-words internals gui-words internals
part explorer-words

18 constant key-run                      \ Ctrl-R

include applications/files/actions.fs
include applications/files/dialogs.fs
include applications/files/attributes.fs
include applications/files/window.fs
