\ What the kernel and the processes of windows both need: the state of an interface, and the words that define windows, fields
\ and menus, as a program at the prompt runs these in the kernel. Drawing them is the work of processes (user/ui).

default-words file-words internals
part ui-words

include common/ui/interface.fs
include common/ui/fields.fs
include common/ui/windows.fs
include common/ui/menus.fs
include common/ui/choices.fs
