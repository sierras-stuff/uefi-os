\ The server that reads files. What is on a disk can be damaged, or made by somebody else to do harm, so
\ this happens in user mode. Whoever needs a file sends messages to it (common/files/files.fs).

default-words system-words internals file-words internals

include common/files/requests.fs
include user/files/server.fs
