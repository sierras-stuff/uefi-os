\ The driver of USB controllers, and of keyboards, mice and disks that are connected to them. The controllers are of the kind
\ called xHCI, which computers have had since about 2012.

default-words system-words internals driver-words internals input-words internals disk-driver-words internals
part usb-words

include drivers/usb/input.fs
include drivers/usb/controller.fs
include drivers/usb/devices.fs
include drivers/usb/disk.fs
include drivers/usb/usb.fs
