\ Files: changing them on FAT disks, the commands for them, and saving programs. FAT.FS, which reads
\ them, is in the kernel, and has begun this part of the dictionary.

default-words file-words internals

include kernel/files/fat-write.fs
include kernel/files/files.fs
include kernel/files/programs.fs
