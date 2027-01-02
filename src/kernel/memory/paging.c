#include <stdbool.h>
#include <string.h>

#include "boot/efi.h"
#include "cpu/cpu.h"
#include "display/console.h"
#include "memory/memory.h"
#include "memory/paging.h"
#include "platform/apic.h"

#define LARGE_PAGE_SIZE (2ul << 20)

/* Page table entry bits */
#define PRESENT      (1ul << 0)
#define WRITABLE     (1ul << 1)
#define USER         (1ul << 2)     /* User mode may use it. */
#define COMBINED     (1ul << 3)     /* Writes are collected, see use_combined_writes. */
#define UNCACHED     (1ul << 4)
#define LARGE        (1ul << 7)     /* 2 MiB page, in a level 2 entry */
/* The CPU ignores these two. */
#define OWNED        (1ul << 9)     /* The memory is freed with the space. */
#define GIVEN        (1ul << 10)    /* The program has asked for it. */
#define NO_EXECUTE   (1ul << 63)
#define ADDRESS_MASK 0x000ffffffffff000ul

#define CR0_WRITE_PROTECT (1ul << 16)
#define CR4_GLOBAL_PAGES  (1ul << 7)
#define CR4_FIVE_LEVELS   (1ul << 12)
/* These would keep the kernel away from pages of user mode. The code of the kernel is
 * on such pages, as programs run words in it. */
#define CR4_SMEP          (1ul << 20)
#define CR4_SMAP          (1ul << 21)
#define MSR_EFER          0xc0000080
#define MSR_PAGE_KINDS    0x277     /* eight bytes, for combinations of three bits */
#define KIND_COMBINED     1ul
#define EFER_NO_EXECUTE   (1u << 11)

/* linker.ld and entry.asm. All of these are page aligned. */
#define IMAGE_SYMBOL extern __attribute__((visibility("hidden"))) uint8_t
IMAGE_SYMBOL image_base[], text_start[], rodata_start[], data_start[];
IMAGE_SYMBOL stack_guard[], stack_top[], cpu_data_start[], cpu_data_end[], rela_start[];

static uint64_t *root;
static int levels;

static uint64_t page_down(uint64_t address)
{
    return address & ~(PAGE_SIZE - 1);
}

static uint64_t page_up(uint64_t address)
{
    return page_down(address + PAGE_SIZE - 1);
}

/* Makes the CPU use the current tables and forget cached translations. */
static void load_root(void)
{
    __asm__ volatile("mov %0, %%cr3" : : "r"(root) : "memory");
}

static uint64_t *new_table(void)
{
    uint64_t *table = pages_alloc(1);

    if (!table)
        panic("out of memory for page tables");
    return table;
}

/* The entry for an address in a table. Level 1 tables map 4 KiB pages. */
static uint64_t *entry_for(uint64_t *table, uint64_t address, int level)
{
    return &table[address >> (12 + 9 * (level - 1)) & 511];
}

/* Follows an entry to the table below it, creating that table if needed. */
static uint64_t *descend(uint64_t *entry)
{
    if ((*entry & PRESENT) && !(*entry & LARGE))
        return (uint64_t *)(*entry & ADDRESS_MASK);

    uint64_t *table = new_table();

    /* Split a large page into small ones that map the same memory. */
    if (*entry & PRESENT)
        for (uint64_t i = 0; i < 512; i++)
            table[i] = (*entry & ~LARGE) + i * PAGE_SIZE;

    /* What counts is the entry for the page. The kernel sets USER in none of its own. */
    *entry = (uint64_t)table | PRESENT | WRITABLE | USER;
    return table;
}

/* Maps page-aligned addresses to themselves, replacing earlier mappings.
 * Flags of 0 unmap them. */
static void map(uint64_t start, uint64_t end, uint64_t flags)
{
    while (start < end) {
        uint64_t *table = root;
        for (int level = levels; level > 2; level--)
            table = descend(entry_for(table, start, level));
        uint64_t *entry = entry_for(table, start, 2);

        if (start % LARGE_PAGE_SIZE == 0 && end - start >= LARGE_PAGE_SIZE) {
            *entry = start | flags | LARGE;
            start += LARGE_PAGE_SIZE;
        } else {
            *entry_for(descend(entry), start, 1) = start | flags;
            start += PAGE_SIZE;
        }
    }
}

static bool is_ram(uint32_t type)
{
    switch (type) {
    case EFI_LOADER_CODE:
    case EFI_LOADER_DATA:
    case EFI_BOOT_SERVICES_CODE:
    case EFI_BOOT_SERVICES_DATA:
    case EFI_RUNTIME_SERVICES_CODE:
    case EFI_RUNTIME_SERVICES_DATA:
    case EFI_CONVENTIONAL_MEMORY:
    case EFI_ACPI_RECLAIM_MEMORY:
    case EFI_ACPI_NVS_MEMORY:
        return true;
    default:
        return false;
    }
}

/* Makes the CPU honour the NO_EXECUTE bit. */
static void enable_no_execute(void)
{
    uint32_t a = 0x80000001, b, c = 0, d;

    __asm__ volatile("cpuid" : "+a"(a), "=b"(b), "+c"(c), "=d"(d));
    if (!(d & 1u << 20))
        panic("the CPU does not support no-execute pages");

    write_msr(MSR_EFER, read_msr(MSR_EFER) | EFER_NO_EXECUTE);
}

/* Bit 3 of an entry normally means something that the kernel does not need. Here it is for the screen.
 * The processor collects what is written there and sends up to 64 bytes at once, instead of
 * every pixel alone. */
void use_combined_writes(void)
{
    write_msr(MSR_PAGE_KINDS, (read_msr(MSR_PAGE_KINDS) & ~0xff00ul) | KIND_COMBINED << 8);
}

void paging_init(const struct boot_info *info)
{
    uint64_t cr0, cr4;

    __asm__ volatile("mov %%cr0, %0" : "=r"(cr0));
    __asm__ volatile("mov %%cr4, %0" : "=r"(cr4));

    /* The number of levels cannot change while paging is on, so keep what the
     * firmware chose. */
    levels = cr4 & CR4_FIVE_LEVELS ? 5 : 4;
    root = new_table();

    const struct efi_memory_descriptor *d;
    for (uint64_t i = 0; (d = memory_map_entry(info, i)); i++)
        if (is_ram(d->type))
            map(d->physical_start, d->physical_start + d->pages * PAGE_SIZE,
                PRESENT | WRITABLE | NO_EXECUTE);

    if (info->fb.pixels) {
        uint64_t start = (uint64_t)info->fb.pixels;
        uint64_t end = start + (uint64_t)info->fb.stride * info->fb.height * info->fb.scale * 4;

        map(page_down(start), page_up(end),
            PRESENT | WRITABLE | COMBINED | NO_EXECUTE);
    }

    /* Tighten the kernel image: only code can run, and only data can change. */
    map((uint64_t)image_base, (uint64_t)text_start, PRESENT | NO_EXECUTE);
    map((uint64_t)text_start, (uint64_t)rodata_start, PRESENT);
    map((uint64_t)rodata_start, (uint64_t)data_start, PRESENT | NO_EXECUTE);

    map(0, PAGE_SIZE, 0);
    map((uint64_t)stack_guard, (uint64_t)stack_guard + PAGE_SIZE, 0);

    enable_no_execute();
    use_combined_writes();
    /* Without this, the kernel itself could write to read-only pages. */
    __asm__ volatile("mov %0, %%cr0" : : "r"(cr0 | CR0_WRITE_PROTECT));
    /* Global pages would survive the switch, so drop any the firmware made. */
    __asm__ volatile("mov %0, %%cr4" : : 
                     "r"(cr4 & ~(CR4_GLOBAL_PAGES | CR4_SMEP | CR4_SMAP)));
    load_root();
}

void *map_device(uint64_t address, uint64_t size)
{
    map(page_down(address), page_up(address + size),
        PRESENT | WRITABLE | UNCACHED | NO_EXECUTE);
    load_root();
    return (void *)address;
}

void set_executable(void *pages, uint64_t count, bool executable)
{
    map((uint64_t)pages, (uint64_t)pages + count * PAGE_SIZE,
        executable ? PRESENT : PRESENT | WRITABLE | NO_EXECUTE);
    load_root();
}

void unmap_page(void *page)
{
    map((uint64_t)page, (uint64_t)page + PAGE_SIZE, 0);
    load_root();
}

/* ---- Address spaces for user mode */

static uint64_t flags_for(enum space_use use)
{
    switch (use) {
    case SPACE_KERNEL:    return PRESENT | WRITABLE | NO_EXECUTE;
    case SPACE_CODE:      return PRESENT | USER;
    case SPACE_OWN_CODE:  return PRESENT | USER | OWNED;
    case SPACE_READ_ONLY: return PRESENT | USER | NO_EXECUTE;
    case SPACE_OWN:       return PRESENT | USER | WRITABLE | NO_EXECUTE | OWNED;
    case SPACE_GUARD:     return PRESENT | NO_EXECUTE | OWNED;
    case SPACE_GIVEN:     return PRESENT | USER | WRITABLE | NO_EXECUTE | OWNED | GIVEN;
    case SPACE_SHARED:    return PRESENT | USER | WRITABLE | NO_EXECUTE;
    case SPACE_DEVICE:    return PRESENT | USER | WRITABLE | NO_EXECUTE | UNCACHED;
    case SPACE_SCREEN:    return PRESENT | USER | WRITABLE | NO_EXECUTE | COMBINED;
    }
    return 0;
}

void space_map(uint64_t *space, const void *address, const void *memory,
               uint64_t count, enum space_use use)
{
    for (uint64_t i = 0; i < count; i++) {
        uint64_t at = (uint64_t)address + i * PAGE_SIZE;
        uint64_t *table = space;

        for (int level = levels; level > 1; level--)
            table = descend(entry_for(table, at, level));
        *entry_for(table, at, 1) = ((uint64_t)memory + i * PAGE_SIZE) | flags_for(use);
    }
}

/* Returns the entry for a page, or NULL if there is no table for it. */
static uint64_t *page_entry(uint64_t *space, uint64_t address)
{
    uint64_t *table = space;

    /* The CPU does not accept others. These have no entry of their own, so they would
     * look like some other address. */
    if (address >> (12 + 9 * levels - 1))
        return NULL;
    for (int level = levels; level > 1; level--) {
        uint64_t entry = *entry_for(table, address, level);
        if (!(entry & PRESENT))
            return NULL;
        table = (uint64_t *)(entry & ADDRESS_MASK);
    }
    return entry_for(table, address, 1);
}

static uint64_t entry_or_none(uint64_t *space, uint64_t address)
{
    const uint64_t *entry = page_entry(space, address);
    return entry ? *entry : 0;
}

bool space_has(uint64_t *space, const void *address)
{
    return entry_or_none(space, (uint64_t)address) & PRESENT;
}

/* Copies if all pages have exactly these of the flags in the mask. */
static bool copy_checked(uint64_t *space, uint64_t address, void *memory, uint64_t length,
                         bool to_space, uint64_t mask, uint64_t needed)
{
    uint8_t *ours = memory;

    if (address + length < address)
        return false;
    while (length) {
        uint64_t entry = entry_or_none(space, address);
        uint64_t offset = address % PAGE_SIZE, part = PAGE_SIZE - offset;

        if ((entry & mask) != needed)
            return false;
        if (part > length)
            part = length;
        uint8_t *theirs = (uint8_t *)(entry & ADDRESS_MASK) + offset;
        memcpy(to_space ? theirs : ours, to_space ? ours : theirs, part);
        address += part;
        ours += part;
        length -= part;
    }
    return true;
}

bool space_copy(uint64_t *space, uint64_t address, void *memory, uint64_t length,
                bool to_space)
{
    uint64_t needed = PRESENT | USER | (to_space ? WRITABLE : 0);

    return copy_checked(space, address, memory, length, to_space, needed, needed);
}

/* The kernel writes through its own address of the page, where nothing can run. */
bool space_write_code(uint64_t *space, uint64_t address, const void *code, uint64_t length)
{
    return copy_checked(space, address, (void *)code, length, true,
                        PRESENT | USER | OWNED | WRITABLE | NO_EXECUTE, PRESENT | USER | OWNED);
}

/* A page of the kernel can later be at an address that has a copy in the space. */
static bool is_unused(uint64_t *space, const uint8_t *pages, uint64_t count)
{
    for (uint64_t i = 0; i < count; i++)
        if (entry_or_none(space, (uint64_t)pages + i * PAGE_SIZE) & PRESENT)
            return false;
    return true;
}

/* Allocates empty pages that no copy in the spaces is in the way of. OTHER can be NULL. */
static void *suitable_pages(uint64_t *space, uint64_t *other, uint64_t count)
{
    uint8_t *unsuitable[8];
    int tries = 0;
    uint8_t *pages;

    while ((pages = pages_alloc(count)) &&
           !(is_unused(space, pages, count) && (!other || is_unused(other, pages, count)))) {
        unsuitable[tries++] = pages;
        pages = NULL;
        if (tries == 8)
            break;
    }
    while (tries)
        pages_free(unsuitable[--tries], count);
    return pages;
}

void *space_pages(uint64_t *space, uint64_t count, enum space_use use)
{
    void *pages = suitable_pages(space, NULL, count);

    if (pages)
        space_map(space, pages, pages, count, use);
    return pages;
}

void *space_shared_pages(uint64_t *space, uint64_t *other, uint64_t count)
{
    void *pages = suitable_pages(space, other, count);

    if (pages) {
        space_map(space, pages, pages, count, SPACE_SHARED);
        if (other)
            space_map(other, pages, pages, count, SPACE_SHARED);
    }
    return pages;
}

void space_unmap(uint64_t *space, const void *address, uint64_t count)
{
    for (uint64_t i = 0; i < count; i++) {
        uint64_t *entry = page_entry(space, (uint64_t)address + i * PAGE_SIZE);
        if (entry)
            *entry = 0;
    }
}

bool space_map_device(uint64_t *space, uint64_t address, uint64_t count, enum space_use use)
{
    if (!is_unused(space, (const uint8_t *)address, count))
        return false;
    space_map(space, (void *)address, (void *)address, count, use);
    return true;
}

bool space_free_pages(uint64_t *space, uint64_t address, uint64_t count)
{
    if (address % PAGE_SIZE || !count)
        return false;
    for (uint64_t i = 0; i < count; i++)
        if (!(entry_or_none(space, address + i * PAGE_SIZE) & GIVEN))
            return false;
    for (uint64_t i = 0; i < count; i++)
        *page_entry(space, address + i * PAGE_SIZE) = 0;
    pages_free((void *)address, count);
    return true;
}

/* Every page belongs to the image or was copied from it, except for what the CPU needs,
 * which stays the same and is inaccessible. */
static void map_image(uint64_t *space)
{
    space_map(space, text_start, text_start, (rodata_start - text_start) / PAGE_SIZE,
              SPACE_CODE);
    space_map(space, rodata_start, rodata_start, (data_start - rodata_start) / PAGE_SIZE,
              SPACE_READ_ONLY);
    space_map(space, cpu_data_start, cpu_data_start,
              (cpu_data_end - cpu_data_start) / PAGE_SIZE, SPACE_KERNEL);
}

bool space_copy_pages(uint64_t *space, const void *address, uint64_t count)
{
    const uint8_t *from = address;

    for (uint64_t i = 0; i < count; i++, from += PAGE_SIZE) {
        void *copy = pages_alloc(1);
        if (!copy)
            return false;
        memcpy(copy, from, PAGE_SIZE);
        space_map(space, from, copy, 1, SPACE_OWN);
    }
    return true;
}

uint64_t *space_new(void)
{
    uint64_t *space = new_table();

    map_image(space);
    /* The stack of the kernel is left out. */
    if (!space_copy_pages(space, cpu_data_end,
                          (stack_guard - cpu_data_end) / PAGE_SIZE) ||
        !space_copy_pages(space, stack_top, (rela_start - stack_top) / PAGE_SIZE)) {
        space_free(space);
        return NULL;
    }
    /* A copy of the time would stand still. */
    pages_free((void *)(entry_or_none(space, (uint64_t)&clock_page) & ADDRESS_MASK), 1);
    space_map(space, &clock_page, &clock_page, 1, SPACE_READ_ONLY);
    return space;
}

static void free_table(uint64_t *table, int level)
{
    for (int i = 0; i < 512; i++) {
        void *below = (void *)(table[i] & ADDRESS_MASK);

        if (!(table[i] & PRESENT))
            continue;
        if (level > 1)
            free_table(below, level - 1);
        else if (table[i] & OWNED)
            pages_free(below, 1);
    }
    pages_free(table, 1);
}

static uint64_t count_table(const uint64_t *table, int level)
{
    uint64_t count = 1;                 /* the table itself */

    for (int i = 0; i < 512; i++)
        if (!(table[i] & PRESENT))
            continue;
        else if (level > 1)
            count += count_table((const uint64_t *)(table[i] & ADDRESS_MASK), level - 1);
        else if (table[i] & OWNED)
            count++;
    return count;
}

uint64_t space_count(const uint64_t *space)
{
    return count_table(space, levels);
}

void space_free(uint64_t *space)
{
    free_table(space, levels);
}
