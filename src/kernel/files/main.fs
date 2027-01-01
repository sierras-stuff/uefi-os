\ Allowing changes to a disk, the disk of the system, creating a data disk, saving programs, and HELP

default-words file-words internals

include kernel/files/allow.fs
include kernel/files/system-disk.fs
include kernel/files/programs.fs

default-words system-words internals driver-words internals file-words internals
include kernel/files/new-data.fs
include kernel/files/help.fs
