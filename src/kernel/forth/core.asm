; The parts of Forth that the kernel contains. The last one loads all others, which the loader has
; read from the disk (boot/files.c), beginning with load.fs. A later file can use the words of an
; earlier one.
section .rodata
global core_start:data hidden
global core_end:data hidden
core_start:
    incbin "src/common/language/first.fs"
    incbin "src/common/language/core.fs"
    incbin "src/common/language/tables.fs"
    incbin "src/common/language/wordlists.fs"
    incbin "src/common/language/numbers.fs"
    incbin "src/kernel/files/boot.fs"
core_end:

section .note.GNU-stack progbits noalloc noexec nowrite
