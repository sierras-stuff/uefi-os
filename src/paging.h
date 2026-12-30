#ifndef PAGING_H
#define PAGING_H

#include "boot.h"

/* Replaces the firmware's page tables with our own. Needs the page allocator.
 *
 * RAM and the framebuffer stay mapped at their physical addresses. Anything
 * else faults when touched, including page 0 (NULL) and the page below the
 * kernel stack. */
void paging_init(const struct boot_info *info);

#endif
