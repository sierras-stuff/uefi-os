\ Touchpads of laptops with AMD processors. Such a touchpad is on an I2C bus, which is slow and has two wires, and talks as USB
\ devices do (HID over I2C). The firmware only says in its programs where the touchpad is.

default-words system-words internals driver-words internals hid-words touchpad-words
part i2c-touchpad-words

include drivers/i2c-touchpad/firmware.fs
include drivers/i2c-touchpad/controller.fs
include drivers/i2c-touchpad/device.fs
include drivers/i2c-touchpad/server.fs
