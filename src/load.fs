\ What the system loads when it starts, from the folder forth on the disk that it starts from. The
\ files that core.asm lists come before that, and are in the kernel.
\
\ The folder of a file says where its words run:
\
\   kernel/   in kernel mode, where they can reach everything
\   user/     in a process, in user mode. What they need from outside are services and messages.
\   common/   in both, each with its own copy of the variables
\
\ MAIN.FS in each folder loads the other files there. It also says which wordlists they use, and
\ begins their own with PART. A file can only use words of the ones before it. For an application, the
\ files of both sides have one list.
\
\ Applications, drivers and libraries are not here, except for the assembler, as the system has words in machine code.
\ All others are loaded by the process that runs them (common/system/program-files.fs).

include common/language/main.fs          \ also the assembler
include kernel/system/main.fs            \ also the drivers
include common/graphics/main.fs
include user/drivers/main.fs
include kernel/graphics/main.fs
include kernel/drivers/start.fs
include user/net/main.fs
include common/net/main.fs
include user/files/main.fs
include common/files/main.fs
include kernel/files/main.fs
include common/ui/main.fs
include user/ui/main.fs
include kernel/ui/main.fs
include kernel/gui/main.fs
include user/desktop/main.fs
