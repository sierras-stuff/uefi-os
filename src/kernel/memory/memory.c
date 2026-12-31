/* Physical page allocator: one bit per page, set when the page is in use or
 * is not memory that the kernel may use.
 *
 * Physical addresses are used directly as pointers, because the page tables of the firmware and of
 * the kernel both map memory at its physical address. */
#include <stdbool.h>
#include <string.h>

#include "boot/efi.h"
#include "display/console.h"
#include "memory/memory.h"

/* Never hand out the first MiB. It contains page 0, whose address is NULL, and
 * starting other processors needs memory down there. */
#define FIRST_PAGE (0x100000 / PAGE_SIZE)
/* From here on, devices use the first MiB. */
#define LOW_END (0xa0000 / PAGE_SIZE)

static uint64_t *bitmap;
static uint64_t page_count;     /* Pages covered by the bitmap. */
static uint64_t free_count;
static uint64_t usable_low_page;    /* See low_page. 0 if there is none. */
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

/* Gets the pages of a memory map entry, leaving out those below FIRST_PAGE. */
static void page_range(const struct efi_memory_descriptor *d,
                       uint64_t *start, uint64_t *end)
{
    *start = d->physical_start / PAGE_SIZE;
    *end = *start + d->pages;
    if (*start < FIRST_PAGE)
        *start = FIRST_PAGE;
    if (*end < *start)
        *end = *start;
}

/* Used by the firmware until it hands over the machine. */
static bool is_boot_services(uint32_t type)
{
    return type == EFI_BOOT_SERVICES_CODE || type == EFI_BOOT_SERVICES_DATA;
}

/* Takes the last page of a range that is suitable. */
static void find_low_page(const struct efi_memory_descriptor *d)
{
    uint64_t start = d->physical_start / PAGE_SIZE, end = start + d->pages;

    if (end > LOW_END)
        end = LOW_END;
    if (end > start && end - 1 > usable_low_page)
        usable_low_page = end - 1;
}

void memory_init(const struct boot_info *info)
{
    const struct efi_memory_descriptor *d;
    uint64_t start, end;

    /* Cover the memory that memory_reclaim adds later, too. */
    for (uint64_t i = 0; (d = memory_map_entry(info, i)); i++) {
        page_range(d, &start, &end);
        if (d->type != EFI_CONVENTIONAL_MEMORY && !is_boot_services(d->type))
            continue;
        if (end > page_count)
            page_count = end;
        find_low_page(d);
    }

    /* The bitmap itself goes in the first free range with enough room. */
    uint64_t words = (page_count + 63) / 64;
    uint64_t bitmap_pages = (words * 8 + PAGE_SIZE - 1) / PAGE_SIZE;

    for (uint64_t i = 0; !bitmap && (d = memory_map_entry(info, i)); i++) {
        page_range(d, &start, &end);
        if (d->type == EFI_CONVENTIONAL_MEMORY && end - start >= bitmap_pages)
            bitmap = (uint64_t *)(start * PAGE_SIZE);
    }
    if (!bitmap)
        panic("no room for the page bitmap");

    /* Everything counts as used unless the map lists it as free. */
    for (uint64_t i = 0; i < words; i++)
        bitmap[i] = ~0ull;
    for (uint64_t i = 0; (d = memory_map_entry(info, i)); i++) {
        page_range(d, &start, &end);
        if (d->type == EFI_CONVENTIONAL_MEMORY)
            mark_free(start, end - start);
    }
    mark_used((uint64_t)bitmap / PAGE_SIZE, bitmap_pages);
}

void memory_reclaim(const struct boot_info *info)
{
    const struct efi_memory_descriptor *d;
    uint64_t start, end;

    for (uint64_t i = 0; (d = memory_map_entry(info, i)); i++) {
        page_range(d, &start, &end);
        if (is_boot_services(d->type))
            mark_free(start, end - start);
    }
    search_start = 0;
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
            /* What the firmware or an earlier owner left there must not matter. */
            return memset((void *)(first * PAGE_SIZE), 0, count * PAGE_SIZE);
        }
    }
    return NULL;
}

bool pages_in_use(const void *address, uint64_t count)
{
    uint64_t page = (uint64_t)address / PAGE_SIZE;

    if ((uint64_t)address % PAGE_SIZE || page < FIRST_PAGE ||
        page > page_count || count > page_count - page)
        return false;
    for (uint64_t i = 0; i < count; i++)
        if (!is_used(page + i))
            return false;
    return true;
}

void pages_free(void *address, uint64_t count)
{
    uint64_t page = (uint64_t)address / PAGE_SIZE;

    if (!pages_in_use(address, count))
        panic("pages_free: those pages are not allocated");
    mark_free(page, count);
    if (page < search_start)
        search_start = page;
}

uint64_t pages_available(void)
{
    return free_count;
}

void *low_page(void)
{
    return (void *)(usable_low_page * PAGE_SIZE);
}
