#ifndef PAGING_H
#define PAGING_H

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

/* Makes a page fault when touched. */
void unmap_page(void *page);

#endif
