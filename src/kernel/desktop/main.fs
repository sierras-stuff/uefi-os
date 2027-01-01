\ The desktop: the order of the windows, and what a frame consists of. It keeps its state to itself. The kernel has the
\ windows, and the desktop only knows their numbers. It asks for everything else with the words that kernel/gui
\ exports for it, and the kernel uses none of the words here. So this can become a process.

default-words file-words internals ui-words internals gui-words
part desktop-words

include kernel/desktop/order.fs
include kernel/desktop/menu-bar.fs
include kernel/desktop/dialog.fs
include kernel/desktop/frame.fs
