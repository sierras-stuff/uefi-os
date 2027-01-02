\ Interfaces of processes, as the kernel sees them. This adds to the list of common/ui/.

default-words file-words internals driver-words internals ui-words internals
include kernel/ui/process.fs

default-words system-words internals ui-words internals
include kernel/ui/shared.fs

default-words system-words internals driver-words internals ui-words internals
include kernel/ui/frames.fs

default-words file-words internals driver-words internals ui-words internals
include kernel/ui/hosts.fs
include kernel/ui/scale.fs

default-words system-words internals file-words internals driver-words internals ui-words internals
include kernel/ui/options.fs
include kernel/ui/settings.fs
