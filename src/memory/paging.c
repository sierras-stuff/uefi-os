#include <stdbool.h>

#include "boot/efi.h"
#include "cpu/cpu.h"
#include "display/console.h"
#include "memory/memory.h"
#include "memory/paging.h"

#define LARGE_PAGE_SIZE (2ul << 20)

/* Page table entry bits */
#define PRESENT      (1ul << 0)
#define WRITABLE     (1ul << 1)
#define UNCACHED     (1ul << 4)
#define LARGE        (1ul << 7)     /* 2 MiB page, in a level 2 entry */
#define NO_EXECUTE   (1ul << 63)
#define ADDRESS_MASK 0x000ffffffffff000ul

#define CR0_WRITE_PROTECT (1ul << 16)
#define CR4_GLOBAL_PAGES  (1ul << 7)
#define CR4_FIVE_LEVELS   (1ul << 12)
#define MSR_EFER          0xc0000080
#define EFER_NO_EXECUTE   (1u << 11)

/* linker.ld and entry.asm. All of these are page aligned. */
#define IMAGE_SYMBOL extern __attribute__((visibility("hidden"))) uint8_t
IMAGE_SYMBOL image_base[], text_start[], rodata_start[], data_start[];
IMAGE_SYMBOL stack_guard[];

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
    for (int i = 0; i < 512; i++)
        table[i] = 0;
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

    *entry = (uint64_t)table | PRESENT | WRITABLE;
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
        uint64_t end = start + (uint64_t)info->fb.stride * info->fb.height * 4;

        map(page_down(start), page_up(end),
            PRESENT | WRITABLE | UNCACHED | NO_EXECUTE);
    }

    /* Tighten the kernel image: only code can run, and only data can change. */
    map((uint64_t)image_base, (uint64_t)text_start, PRESENT | NO_EXECUTE);
    map((uint64_t)text_start, (uint64_t)rodata_start, PRESENT);
    map((uint64_t)rodata_start, (uint64_t)data_start, PRESENT | NO_EXECUTE);

    map(0, PAGE_SIZE, 0);
    map((uint64_t)stack_guard, (uint64_t)stack_guard + PAGE_SIZE, 0);

    enable_no_execute();
    /* Without this, the kernel itself could write to read-only pages. */
    __asm__ volatile("mov %0, %%cr0" : : "r"(cr0 | CR0_WRITE_PROTECT));
    /* Global pages would survive the switch, so drop any the firmware made. */
    __asm__ volatile("mov %0, %%cr4" : : "r"(cr4 & ~CR4_GLOBAL_PAGES));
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
