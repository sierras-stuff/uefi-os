#ifndef MEMORY_H
#define MEMORY_H

#include <stdint.h>

#include "boot.h"

#define PAGE_SIZE 4096ul

/* Finds the free memory in the firmware's memory map. Call once, before the
 * functions below. */
void memory_init(const struct boot_info *info);

/* Returns `count` physically contiguous pages, or NULL if there is no such
 * run. The contents are whatever was there before. */
void *pages_alloc(uint64_t count);

/* Returns pages to the allocator. `count` may cover all or part of an earlier
 * allocation. Freeing a page that is already free is a panic. */
void pages_free(void *address, uint64_t count);

uint64_t pages_available(void);

#endif
