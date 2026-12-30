\ Files as programs use them, in the kernel and in processes, and the commands that show them. FAT.FS, which
\ knows the format of the disks, is in the kernel, and has begun this part of the dictionary.

default-words system-words internals file-words internals

include common/files/files.fs
include common/files/changes.fs
include common/files/attributes.fs
include common/files/commands.fs
