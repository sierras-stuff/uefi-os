; The parts of Forth that the kernel contains: only what it takes to read a FAT disk.
; The last one loads all others from there, in the order of load.fs. A later file can
; use the words of an earlier one.
section .rodata
global core_start:data hidden
global core_end:data hidden
core_start:
    incbin "src/forth/kernel.fs"
    incbin "src/forth/core.fs"
    incbin "src/forth/system/wordlists.fs"
    incbin "src/forth/system/numbers.fs"
    incbin "src/forth/system/pci.fs"
    incbin "src/forth/system/sata.fs"
    incbin "src/forth/files/fat.fs"
    incbin "src/forth/files/boot.fs"
core_end:

section .note.GNU-stack progbits noalloc noexec nowrite
