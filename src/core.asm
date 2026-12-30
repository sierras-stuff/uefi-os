; The part of the Forth system that is written in Forth.
section .rodata
global core_start:data hidden
global core_end:data hidden
core_start:
    incbin "src/core.fs"
core_end:

section .note.GNU-stack progbits noalloc noexec nowrite
