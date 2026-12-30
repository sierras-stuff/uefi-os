\ The basic words that are not in the kernel, tasks and processes.
\
\ Some of these files are written in assembly, and some need the drivers. So those two folders are
\ loaded in between, and afterwards this goes on with its own part of the dictionary, which
\ wordlists.fs has begun in the kernel.

default-words system-words internals
include system/functions.fs
include system/word-kinds.fs
include system/names.fs

include assembler/main.fs

default-words system-words internals
include system/code-words.fs
include system/show-words.fs
include system/tasks.fs

include drivers/main.fs

default-words system-words internals
include system/keys.fs
include system/program.fs
include system/power.fs
include system/schedule.fs
include system/processes.fs
include system/forget.fs
