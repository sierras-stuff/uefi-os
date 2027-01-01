\ What drivers need from the kernel: interrupts, the queue of keys, the place of the mouse, and devices that the firmware
\ no longer uses. Starting the other processors is also here. The drivers themselves are in the folder drivers/, and run in
\ user mode.

default-words system-words internals
part driver-words

include kernel/drivers/interrupts.fs
include kernel/drivers/processors.fs
include kernel/drivers/shared-loops.fs
include kernel/drivers/input.fs
include kernel/drivers/serial.fs
include kernel/drivers/mouse.fs
include kernel/drivers/message-interrupts.fs
include kernel/drivers/firmware.fs
