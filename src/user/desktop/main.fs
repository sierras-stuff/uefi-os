\ The desktop: the order of the windows, the menu bar and the dialogs. A process draws it, and the kernel uses none of the
\ words here. The kernel has the windows, and the desktop only knows their numbers. It asks for everything else with the
\ words that kernel/gui exports for it, which are services (kernel/gui/desktop-process.fs).

default-words file-words internals driver-words internals ui-words internals gui-words
part desktop-words

include user/desktop/canvas.fs
include user/desktop/late.fs
include user/desktop/background.fs

default-words file-words internals ui-words internals gui-words desktop-words internals
include user/desktop/order.fs
include user/desktop/menu-bar.fs
include user/desktop/dialog.fs
include user/desktop/frame.fs

\ Here the kernel gets to know which words its process runs.
' desktop-frame ' begin-desktop desktop-runs
