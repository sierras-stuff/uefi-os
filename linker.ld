/* Lays the kernel out as a position-independent ELF file whose sections map
 * directly onto the PE sections that objcopy produces. */
ENTRY(efi_main)

SECTIONS
{
    . = 0;
    image_base = .;
    . = 0x1000;     /* Room for the PE headers. */

    .text   : ALIGN(4096) { text_start = .; *(.text .text.*) }
    .rodata : ALIGN(4096) { rodata_start = .; *(.rodata .rodata.*) }

    /* .bss lives inside .data so that the PE file always reserves it. */
    .data   : ALIGN(4096) {
        data_start = .;
        *(.data .data.*)
        *(.got .got.*)
        *(.bss .bss.*) *(COMMON)
        . = ALIGN(16);
    }

    /* ELF relocations, which efi_main applies to its own image. */
    .rela   : ALIGN(4096) {
        rela_start = .;
        *(.rela .rela.*)
        rela_end = .;
    }

    /* An empty PE relocation block (see entry.asm): marks the image as
     * loadable at any address. */
    .reloc  : ALIGN(4096) { KEEP(*(.reloc)) }

    .dynamic : ALIGN(4096) { *(.dynamic) }
    .dynsym  : { *(.dynsym) }
    .dynstr  : { *(.dynstr) }
    .hash    : { *(.hash .gnu.hash) }

    /DISCARD/ : { *(.comment) *(.note .note.*) *(.eh_frame) }
}
