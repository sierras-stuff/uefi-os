; The parts of the Forth system that are written in Forth. A later file can use the
; words of an earlier one. The files in a folder share a wordlist, which the first
; one begins and the last one ends.
section .rodata
global core_start:data hidden
global core_end:data hidden
core_start:
    incbin "src/forth/core.fs"
    incbin "src/forth/system/wordlists.fs"
    incbin "src/forth/system/numbers.fs"
    incbin "src/forth/system/show-words.fs"
    incbin "src/forth/system/tasks.fs"
    incbin "src/forth/system/keys.fs"
    incbin "src/forth/system/program.fs"
    incbin "src/forth/system/pci.fs"
    incbin "src/forth/system/sata.fs"
    incbin "src/forth/system/power.fs"
    incbin "src/forth/system/forget.fs"
    incbin "src/forth/net/card.fs"
    incbin "src/forth/net/ethernet.fs"
    incbin "src/forth/net/ip.fs"
    incbin "src/forth/net/udp.fs"
    incbin "src/forth/net/dhcp.fs"
    incbin "src/forth/net/dns.fs"
    incbin "src/forth/net/network.fs"
    incbin "src/forth/assembler/code.fs"
    incbin "src/forth/assembler/operands.fs"
    incbin "src/forth/assembler/instructions.fs"
    incbin "src/forth/assembler/assemble.fs"
    incbin "src/forth/see/definitions.fs"
    incbin "src/forth/see/machine-code.fs"
    incbin "src/forth/see/see.fs"
    incbin "src/forth/files/our-disk.fs"
    incbin "src/forth/files/fat.fs"
    incbin "src/forth/files/fat-write.fs"
    incbin "src/forth/files/files.fs"
    incbin "src/forth/files/programs.fs"
    incbin "src/forth/ui/interface.fs"
    incbin "src/forth/ui/widgets.fs"
    incbin "src/forth/ui/fields.fs"
    incbin "src/forth/ui/windows.fs"
    incbin "src/forth/gui/apps.fs"
    incbin "src/forth/gui/menu.fs"
    incbin "src/forth/gui/forth-window.fs"
    incbin "src/forth/gui/desktop.fs"
    incbin "src/forth/editor/text.fs"
    incbin "src/forth/editor/changes.fs"
    incbin "src/forth/editor/files.fs"
    incbin "src/forth/editor/window.fs"
    incbin "src/forth/editor/commands.fs"
    incbin "src/forth/explorer.fs"
core_end:

section .note.GNU-stack progbits noalloc noexec nowrite
