\ The server for files. What is on a disk can be damaged, or made by somebody else to do harm, so this
\ happens in user mode. Whoever needs a file sends messages to it (common/files/files.fs).

default-words system-words internals driver-words internals file-words internals

include common/files/memory.fs
include common/files/requests.fs
include common/files/names.fs
include user/files/fat.fs
include user/files/fat-write.fs
include user/files/catalog.fs
include user/files/blocks.fs
include user/files/index.fs
include user/files/data.fs
include user/files/query.fs
include user/files/new-data.fs
include user/files/server.fs
