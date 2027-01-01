\ Drivers in user mode. Each is a server (kernel/system/servers.fs), and adds its words to those of the
\ drivers in the kernel. They start here, so that nothing has to wait for them later.

default-words system-words internals driver-words internals
include user/drivers/graphics.fs
include user/drivers/clock.fs
include user/drivers/keyboard.fs
include user/drivers/mouse.fs
include user/drivers/usb-input.fs
include user/drivers/ps2.fs
include user/drivers/serial.fs
include user/drivers/partitions.fs
include user/drivers/disks.fs
include user/drivers/sata.fs
include user/drivers/nvme.fs
include user/drivers/usb-controller.fs
include user/drivers/usb-devices.fs
include user/drivers/usb-disk.fs
include user/drivers/usb.fs
include user/drivers/start-disks.fs
