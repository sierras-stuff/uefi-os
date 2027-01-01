; The parts of Forth that the kernel contains: only what it takes to read a FAT disk.
; The last one loads all others from there, beginning with load.fs. A later file can
; use the words of an earlier one.
section .rodata
global core_start:data hidden
global core_end:data hidden
core_start:
    incbin "src/common/language/first.fs"
    incbin "src/common/language/core.fs"
    incbin "src/common/language/wordlists.fs"
    incbin "src/common/language/numbers.fs"
    incbin "src/kernel/system/pci.fs"
    incbin "src/kernel/system/drives.fs"
    incbin "src/kernel/system/partitions.fs"
    incbin "src/kernel/system/sata.fs"
    incbin "src/kernel/system/usb.fs"
    incbin "src/kernel/system/usb-devices.fs"
    incbin "src/kernel/system/usb-disk.fs"
    incbin "src/kernel/system/nvme.fs"
    incbin "src/common/files/fat.fs"
    incbin "src/kernel/files/boot.fs"
core_end:

section .note.GNU-stack progbits noalloc noexec nowrite
