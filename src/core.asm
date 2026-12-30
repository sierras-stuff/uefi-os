; The parts of the Forth system that are written in Forth.
section .rodata
global core_start:data hidden
global core_end:data hidden
core_start:
    incbin "src/core.fs"
    incbin "src/files.fs"
    incbin "src/ui.fs"
    incbin "src/gui.fs"
    incbin "src/editor.fs"
core_end:

section .note.GNU-stack progbits noalloc noexec nowrite
