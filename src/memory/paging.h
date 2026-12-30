#ifndef PAGING_H
#define PAGING_H

#include <stdbool.h>

#include "boot/boot.h"

/* Replaces the firmware's page tables with our own. Needs the page allocator.
 *
 * RAM and the framebuffer stay mapped at their physical addresses. Anything
 * else faults when touched, including page 0 (NULL) and the page below the
 * kernel stack. */
void paging_init(const struct boot_info *info);

/* Makes a range of physical memory accessible, uncached. For device registers,
 * and for firmware tables that may lie outside of RAM. */
void *map_device(uint64_t address, uint64_t size);

/* Switches allocated pages between holding code, which is read-only, and data,
 * which cannot run. */
void set_executable(void *pages, uint64_t count, bool executable);

/* Makes a page fault when touched. */
void unmap_page(void *page);

#endif
