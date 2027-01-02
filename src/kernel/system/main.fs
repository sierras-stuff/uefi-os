\ Tasks, the program, and processes. Some of these files need the drivers, which are loaded in between.
\ Like common/language/, this adds to SYSTEM-WORDS.

default-words system-words internals
include kernel/system/tasks.fs
include common/system/waiting.fs
include kernel/system/pci.fs

include kernel/drivers/main.fs

default-words file-words internals driver-words internals system-words internals
include kernel/system/keys.fs
include kernel/system/program.fs
include kernel/system/schedule.fs
include kernel/system/processes.fs
include kernel/system/iommu.fs
include kernel/system/intel-iommu.fs
include kernel/system/amd-iommu.fs
include kernel/system/devices.fs
include common/system/program-files.fs
include user/system/programs.fs
include kernel/system/driver-files.fs
include kernel/system/servers.fs
include kernel/system/sharing.fs
include kernel/system/messages.fs
include kernel/system/device-memory.fs
include common/system/servers.fs
include kernel/system/direct.fs
include common/system/requests.fs
include kernel/system/drives.fs
include kernel/system/disks.fs
include common/system/disks.fs
include kernel/system/acpi-programs.fs
include kernel/system/power.fs
include kernel/system/forget.fs

default-words file-words internals driver-words internals system-words internals
include kernel/system/helpers.fs
include kernel/system/input.fs
include kernel/system/drivers.fs
include kernel/system/usb-servers.fs
include kernel/system/usage.fs
