\ Tasks, the program, and processes. Some of these files need the drivers, which are loaded in between.
\ Like common/language/, this adds to SYSTEM-WORDS.

default-words system-words internals
include kernel/system/tasks.fs
include kernel/system/pci.fs
include kernel/system/drives.fs
include kernel/system/partitions.fs
include kernel/system/sata.fs
include kernel/system/usb.fs
include kernel/system/usb-devices.fs
include kernel/system/usb-disk.fs
include kernel/system/nvme.fs

include kernel/drivers/main.fs

default-words driver-words internals system-words internals
include kernel/system/keys.fs
include kernel/system/program.fs
include kernel/system/power.fs
include kernel/system/schedule.fs
include kernel/system/processes.fs
include kernel/system/iommu.fs
include kernel/system/intel-iommu.fs
include kernel/system/amd-iommu.fs
include kernel/system/devices.fs
include kernel/system/servers.fs
include kernel/system/sharing.fs
include kernel/system/messages.fs
include kernel/system/device-memory.fs
include common/system/servers.fs
include common/system/requests.fs
include kernel/system/disks.fs
include kernel/system/usb-servers.fs
include kernel/system/forget.fs

default-words driver-words internals system-words internals
include kernel/system/helpers.fs
include kernel/system/input.fs
