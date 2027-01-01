\ Starts the drivers for the hardware of this computer (kernel/system/drivers.fs), and adds the disks that they find to the
\ list. This happens as early as possible. If a later file has an error, there are still a keyboard and a screen.

default-words system-words internals driver-words internals
' words-for-drivers note-words
start-drivers find-disks
