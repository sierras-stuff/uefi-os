#ifndef PAGING_H
#define PAGING_H

#include <stdbool.h>

#include "boot/boot.h"

/* Replaces the firmware's page tables with those of the kernel. Needs the page allocator.
 *
 * RAM and the framebuffer stay mapped at their physical addresses. Anything
 * else faults when touched, including page 0 (NULL) and the page below the
 * kernel stack. */
void paging_init(const struct boot_info *info);

/* Every processor has this setting for itself, and all need the same. */
void use_combined_writes(void);

/* Makes a range of physical memory accessible, uncached. For device registers,
 * and for firmware tables that may lie outside of RAM. */
void *map_device(uint64_t address, uint64_t size);

/* Switches allocated pages between holding code, which is read-only, and data,
 * which cannot run. */
void set_executable(void *pages, uint64_t count, bool executable);

/* Makes a page fault when touched. */
void unmap_page(void *page);

/* ---- Address spaces for user mode
 *
 * Each is a set of page tables of its own. It has the code of the kernel, which can be
 * run and read, and a copy of its variables at the same addresses, as they are now.
 * Nothing done there changes memory of the kernel. */

enum space_use {
    SPACE_KERNEL,               /* Only for the kernel, during an interrupt */
    SPACE_CODE,
    SPACE_OWN_CODE,             /* The same, but freed with the space. Only space_write_code can change it. */
    SPACE_READ_ONLY,
    SPACE_OWN,                  /* Writable, and freed with the space */
    SPACE_GUARD,                /* Touching it causes a fault. Freed as well */
    SPACE_GIVEN,                /* The same, but the program can give it back earlier. */
    SPACE_SHARED,               /* Writable. Whoever maps it also has to free it. */
    SPACE_DEVICE,               /* Registers of a device, uncached */
    SPACE_SCREEN,               /* Memory of the screen, where writes are collected */
};

/* Returns NULL if there is not enough memory. */
uint64_t *space_new(void);
void space_free(uint64_t *space);
/* How many pages that would free */
uint64_t space_count(const uint64_t *space);

void space_map(uint64_t *space, const void *address, const void *memory,
               uint64_t count, enum space_use use);

bool space_has(uint64_t *space, const void *address);

/* Adds copies of pages, at the same addresses. */
bool space_copy_pages(uint64_t *space, const void *address, uint64_t count);

/* Allocates empty pages for a space, which are at the same address for the kernel. */
void *space_pages(uint64_t *space, uint64_t count, enum space_use use);
/* The same for two spaces, as SPACE_SHARED. The second can be NULL. */
void *space_shared_pages(uint64_t *space, uint64_t *other, uint64_t count);
/* Takes pages out of a space, without freeing them. It must not be running. */
void space_unmap(uint64_t *space, const void *address, uint64_t count);
/* False if the space already has something there */
bool space_map_device(uint64_t *space, uint64_t address, uint64_t count, enum space_use use);
/* Only for SPACE_GIVEN. False if these are not such pages. */
bool space_free_pages(uint64_t *space, uint64_t address, uint64_t count);

/* Copies between memory of the kernel and a space. False if the program itself could
 * not have done that. */
bool space_copy(uint64_t *space, uint64_t address, void *memory, uint64_t length,
                bool to_space);

/* Writes machine code to pages of SPACE_OWN_CODE. False if these are others. */
bool space_write_code(uint64_t *space, uint64_t address, const void *code, uint64_t length);

#endif
