#ifndef BOOT_H
#define BOOT_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

struct efi_memory_descriptor;    /* efi.h */
struct efi_boot_services;

/* On a screen with small pixels, everything is drawn larger. One pixel of the width and the height
 * then stands for SCALE by SCALE on the screen, and only what writes to it knows about these. */
struct framebuffer {
    volatile uint32_t *pixels;  /* NULL when there is no usable display. */
    uint32_t width, height;
    uint32_t stride;            /* Pixels of the screen per row, including padding. */
    bool red_first;             /* Whether red is in the lowest byte instead of blue. */
    uint32_t scale;
};

/* Everything the kernel learns from the firmware before taking over. */
struct boot_info {
    struct framebuffer fb;
    const uint8_t *memory_map;  /* struct efi_memory_descriptor entries */
    uint64_t memory_map_size;
    uint64_t descriptor_size;
    const void *acpi;           /* ACPI root pointer, or NULL */
};

/* Returns an entry of the memory map, or NULL past the end. */
static inline const struct efi_memory_descriptor *
memory_map_entry(const struct boot_info *info, uint64_t index)
{
    uint64_t offset = index * info->descriptor_size;

    return offset < info->memory_map_size
               ? (const void *)(info->memory_map + offset) : NULL;
}

_Noreturn void kernel_main(const struct boot_info *info);

/* screen.c */
void find_framebuffer(struct efi_boot_services *bs, struct framebuffer *fb);

/* entry.asm */
_Noreturn void enter_kernel(const struct boot_info *info);

#endif
