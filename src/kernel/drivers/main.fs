\ Drivers for the serial port and the screen, what is left of those for input, and starting the other
\ processors. The driver for disks is in system/, because the kernel needs it to load these files, and
\ that for the network card is in kernel/net/. Those for the clock, the keyboard, the mouse and input
\ from the serial port are in user/drivers/.

default-words system-words internals
part driver-words

include kernel/drivers/interrupts.fs
include kernel/drivers/processors.fs
include kernel/drivers/shared-loops.fs
include kernel/drivers/input.fs
include kernel/drivers/serial.fs
include kernel/drivers/mouse.fs
include kernel/drivers/ps2.fs
include kernel/drivers/usb-input.fs
include kernel/drivers/graphics.fs
