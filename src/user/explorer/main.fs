\ The file explorer: a window with the files of all disks. The list is in common/ui/file-list.fs.
\
\ The window has a process of its own. What it needs from the kernel are services, which are in
\ kernel/apps/explorer.fs. Only SHOW-EXPLORER runs in the kernel.

default-words file-words internals ui-words internals gui-words internals editor-words internals
part explorer-words

include kernel/apps/explorer.fs
include user/explorer/actions.fs
include user/explorer/dialogs.fs
include user/explorer/attributes.fs
include user/explorer/window.fs
