; The parts of the Forth system that are written in Forth.
section .rodata
global core_start:data hidden
global core_end:data hidden
core_start:
    incbin "src/forth/core.fs"
    incbin "src/forth/asm.fs"
    incbin "src/forth/see.fs"
    incbin "src/forth/files.fs"
    incbin "src/forth/ui.fs"
    incbin "src/forth/gui.fs"
    incbin "src/forth/editor.fs"
core_end:

section .note.GNU-stack progbits noalloc noexec nowrite
