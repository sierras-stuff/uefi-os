/* Physical page allocator: one bit per page, set when the page is in use or
 * is not memory we may touch.
 *
 * Physical addresses are used directly as pointers, because the firmware's
 * page tables map all memory at its physical address. */
#include <stdbool.h>

#include "console.h"
#include "efi.h"
#include "memory.h"

/* Never hand out the first MiB. It contains page 0, whose address is NULL, and
 * starting other CPU cores later will need memory down there. */
#define FIRST_PAGE (0x100000 / PAGE_SIZE)

static uint64_t *bitmap;
static uint64_t page_count;     /* Pages covered by the bitmap. */
static uint64_t free_count;
static uint64_t search_start;   /* No page below this one is free. */

static bool is_used(uint64_t page)
{
    return bitmap[page / 64] >> (page % 64) & 1;
}

static void mark_used(uint64_t page, uint64_t count)
{
    free_count -= count;
    for (; count; page++, count--)
        bitmap[page / 64] |= 1ull << (page % 64);
}

static void mark_free(uint64_t page, uint64_t count)
{
    free_count += count;
    for (; count; page++, count--)
        bitmap[page / 64] &= ~(1ull << (page % 64));
}

/* Gets the range of pages that map entry `index` lets us use, which is empty
 * for most kinds of memory. Returns false past the end of the map. */
static bool usable_range(const struct boot_info *info, uint64_t index,
                         uint64_t *start, uint64_t *end)
{
    uint64_t offset = index * info->descriptor_size;
    if (offset >= info->memory_map_size)
        return false;

    const struct efi_memory_descriptor *d =
        (const void *)(info->memory_map + offset);

    *start = d->physical_start / PAGE_SIZE;
    *end = *start + d->pages;
    if (*start < FIRST_PAGE)
        *start = FIRST_PAGE;
    if (d->type != EFI_CONVENTIONAL_MEMORY || *end < *start)
        *end = *start;
    return true;
}

void memory_init(const struct boot_info *info)
{
    uint64_t start, end;

    for (uint64_t i = 0; usable_range(info, i, &start, &end); i++)
        if (end > start && end > page_count)
            page_count = end;

    /* The bitmap itself goes in the first range with enough room. */
    uint64_t words = (page_count + 63) / 64;
    uint64_t bitmap_pages = (words * 8 + PAGE_SIZE - 1) / PAGE_SIZE;

    for (uint64_t i = 0; usable_range(info, i, &start, &end); i++) {
        if (end - start >= bitmap_pages && end > start) {
            bitmap = (uint64_t *)(start * PAGE_SIZE);
            break;
        }
    }
    if (!bitmap)
        panic("no room for the page bitmap");

    /* Everything is off limits unless the map says otherwise. */
    for (uint64_t i = 0; i < words; i++)
        bitmap[i] = ~0ull;
    for (uint64_t i = 0; usable_range(info, i, &start, &end); i++)
        mark_free(start, end - start);
    mark_used((uint64_t)bitmap / PAGE_SIZE, bitmap_pages);
}

void *pages_alloc(uint64_t count)
{
    uint64_t run = 0;

    if (!count)
        return NULL;

    for (uint64_t page = search_start; page < page_count; page++) {
        /* Step over 64 used pages at a time. */
        if (page % 64 == 0 && bitmap[page / 64] == ~0ull) {
            run = 0;
            page += 63;
            continue;
        }
        run = is_used(page) ? 0 : run + 1;
        if (run == count) {
            uint64_t first = page - count + 1;

            mark_used(first, count);
            /* A single page always comes from the first free one. */
            if (count == 1)
                search_start = page + 1;
            return (void *)(first * PAGE_SIZE);
        }
    }
    return NULL;
}

void pages_free(void *address, uint64_t count)
{
    uint64_t page = (uint64_t)address / PAGE_SIZE;

    if ((uint64_t)address % PAGE_SIZE || page < FIRST_PAGE ||
        page > page_count || count > page_count - page)
        panic("pages_free: not an allocated address");
    for (uint64_t i = 0; i < count; i++)
        if (!is_used(page + i))
            panic("pages_free: page is already free");

    mark_free(page, count);
    if (page < search_start)
        search_start = page;
}

uint64_t pages_available(void)
{
    return free_count;
}
