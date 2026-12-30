\ The files of Forth that the system loads when it starts, from the folder forth on the disk
\ that it starts from. core.asm has those before them, which are in the kernel.
\
\ A file can only use words of the ones before it. The files in a folder share a part of the
\ dictionary, which the first one begins with PART. It also says which other lists they use.

default-words system-words internals     \ goes on with the part that begins in the kernel
include system/functions.fs
include system/word-kinds.fs
include system/names.fs

include assembler/code.fs
include assembler/operands.fs
include assembler/instructions.fs
include assembler/assemble.fs

default-words system-words internals
include system/code-words.fs
include system/show-words.fs
include system/tasks.fs

include drivers/interrupts.fs
include drivers/input.fs
include drivers/serial.fs
include drivers/keyboard.fs
include drivers/mouse.fs
include drivers/ps2.fs
include drivers/graphics.fs

default-words system-words internals
include system/keys.fs
include system/program.fs
include system/power.fs
include system/processes.fs
include system/forget.fs

include net/card.fs
include net/messages.fs
include net/ethernet.fs
include net/ip.fs
include net/udp.fs
include net/dhcp.fs
include net/dns.fs
include net/tcp.fs
include net/tcp-send.fs
include net/tcp-receive.fs
include net/connect.fs
include net/network.fs
include net/dig.fs

include see/definitions.fs
include see/machine-code.fs
include see/see.fs

include files/fat-write.fs
include files/files.fs
include files/programs.fs

include ui/interface.fs
include ui/widgets.fs
include ui/fields.fs
include ui/windows.fs
include ui/menus.fs
include ui/process.fs

include gui/apps.fs
include gui/menu.fs
include gui/forth-window.fs
include gui/file-list.fs
include gui/dialog.fs
include gui/desktop.fs
include gui/stop.fs

include editor/text.fs
include editor/process.fs
include editor/changes.fs
include editor/files.fs
include editor/search.fs
include editor/keys.fs
include editor/dialogs.fs
include editor/window.fs
include editor/commands.fs

include explorer.fs

include web/fetch.fs
include web/page.fs
include web/window.fs
