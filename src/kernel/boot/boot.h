#ifndef BOOT_H
#define BOOT_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

struct efi_memory_descriptor;    /* efi.h */
struct efi_boot_services;
struct efi_file;

/* What the user wants, from settings.txt. 0 leaves the choice to the loader. */
struct screen_settings {
    bool found;                 /* whether there is such a file */
    uint32_t scale;
    uint32_t width, height;     /* the resolution */
};

enum {
    MAX_RESOLUTIONS = 12,
    LEAST_WIDTH = 640, LEAST_HEIGHT = 400,      /* A larger scale would leave no room for windows. */
};

/* On a screen with small pixels, everything is drawn larger. One pixel of the width and the height
 * then stands for SCALE by SCALE on the screen, and only what writes to it knows about these. */
struct framebuffer {
    volatile uint32_t *pixels;  /* NULL when there is no usable display. */
    uint32_t width, height;
    uint32_t stride;            /* Pixels of the screen per row, including padding. */
    bool red_first;             /* Whether red is in the lowest byte instead of blue. */
    uint32_t scale;

    /* For the settings program (kernel/apps/settings.fs) */
    uint32_t full_width, full_height;   /* in pixels of the screen */
    uint32_t automatic_scale;           /* what the loader would choose for this resolution */
    struct screen_settings wanted;
    uint32_t resolution_count;
    struct { uint32_t width, height; } resolutions[MAX_RESOLUTIONS];    /* the largest first */
};

/* A file of the folder forth. TEXT has its path in that folder, as in "user/clock.fs", and then its
 * contents. Forth uses these (boot.fs). */
struct boot_file {
    struct boot_file *next;
    uint64_t name_length;
    uint64_t size;
    char text[];
};

/* Everything the kernel learns from the firmware before taking over. */
struct boot_info {
    struct framebuffer fb;
    const uint8_t *memory_map;  /* struct efi_memory_descriptor entries */
    uint64_t memory_map_size;
    uint64_t descriptor_size;
    const void *acpi;           /* ACPI root pointer, or NULL */
    struct boot_file *files;    /* a list */
    const uint8_t *first_sector;    /* of the volume that the system started from, or NULL */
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

/* settings.c */
void parse_settings(const char *text, uint64_t size, struct screen_settings *settings);
void read_settings(struct efi_file *disk, struct screen_settings *settings);

/* files.c */
struct efi_file *open_own_disk(void *image, struct efi_boot_services *bs);  /* NULL if there is none */
const uint8_t *read_first_sector(void *image, struct efi_boot_services *bs);     /* NULL if that fails */
void read_files(struct efi_file *disk, struct efi_boot_services *bs, struct boot_file **files);

/* entry.asm */
_Noreturn void enter_kernel(const struct boot_info *info);

#endif
