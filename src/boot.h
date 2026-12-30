#ifndef BOOT_H
#define BOOT_H

#include <stddef.h>
#include <stdint.h>

struct framebuffer {
    volatile uint32_t *pixels;  /* NULL when there is no usable display. */
    uint32_t width, height;
    uint32_t stride;            /* Pixels per row, including padding. */
};

/* Everything the kernel learns from the firmware before taking over. */
struct boot_info {
    struct framebuffer fb;
    const uint8_t *memory_map;  /* struct efi_memory_descriptor entries */
    uint64_t memory_map_size;
    uint64_t descriptor_size;
};

_Noreturn void kernel_main(const struct boot_info *info);

/* entry.asm */
_Noreturn void enter_kernel(const struct boot_info *info);

#endif
