\ What the system loads when it starts, from the folder forth on the disk that it starts from. The
\ files that core.asm lists come before that, and are in the kernel.
\
\ MAIN.FS in each folder loads the other files there. It also says which wordlists they use, and
\ begins their own with PART. A file can only use words of the ones before it.

include system/main.fs                   \ also the assembler and the drivers
include net/main.fs
include see/main.fs
include files/main.fs
include ui/main.fs
include gui/main.fs
include editor/main.fs
include explorer.fs
include web/main.fs
include clock.fs
