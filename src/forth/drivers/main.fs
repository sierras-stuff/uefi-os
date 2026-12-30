\ Drivers for the clock, the keyboard, the mouse, the serial port and the screen, and starting the other
\ processors. The driver for disks is in system/, because the kernel needs it to load these files, and
\ that for the network card is in net/.

default-words system-words internals
part driver-words

include drivers/interrupts.fs
include drivers/clock.fs
include drivers/processors.fs
include drivers/input.fs
include drivers/serial.fs
include drivers/keyboard.fs
include drivers/mouse.fs
include drivers/ps2.fs
include drivers/graphics.fs
