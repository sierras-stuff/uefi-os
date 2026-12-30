/* The other processors: what they need before they can run code of the kernel.
 *
 * drivers/processors.fs finds and starts them, one after the other. Each then sets up its own
 * tables and halts. */
#include <stddef.h>
#include <string.h>

#include "cpu/cpu.h"
#include "cpu/processors.h"
#include "memory/memory.h"
#include "memory/paging.h"

#define CR4_PHYSICAL_EXTENSION (1u << 5)
#define CR4_FIVE_LEVELS        (1u << 12)
#define MSR_EFER               0xc0000080
#define EFER_LONG_MODE_ACTIVE  (1u << 10)

enum { STACK_PAGES = 4 };

/* At the end of the code in processors.asm */
struct start_data {
    uint64_t entry;
    uint64_t cr4;
    uint32_t page_tables;
    uint32_t cr0;
    uint32_t first_cr4;
    uint32_t efer;
    uint32_t protected_address;
    uint16_t protected_segment;
    uint32_t long_address;
    uint16_t long_segment;
    uint16_t gdt_limit;
    uint32_t gdt_address;
} __attribute__((packed));

/* At the start of its stack */
struct processor {
    void *stack_top;            /* processors.asm expects it here. */
    volatile bool running;      /* drivers/processors.fs reads it. */
    struct cpu_tables *tables;
};
_Static_assert(offsetof(struct processor, running) == 8, "layout");

/* processors.asm */
#define START_CODE extern __attribute__((visibility("hidden"))) const uint8_t
START_CODE start_code[], start_data[], start_code_end[];
void processor_entry(void);
void processor_main(struct processor *processor);

/* The one that is being started */
struct processor *starting_processor;

uint64_t processors_prepare(void)
{
    uint8_t *page = low_page();
    uint64_t cr0, cr3, cr4;

    __asm__ volatile("mov %%cr0, %0" : "=r"(cr0));
    __asm__ volatile("mov %%cr3, %0" : "=r"(cr3));
    __asm__ volatile("mov %%cr4, %0" : "=r"(cr4));
    /* They load it while they have only registers of 32 bits. */
    if (!page || cr3 > UINT32_MAX)
        return 0;

    memcpy(page, start_code, start_code_end - start_code);

    struct start_data *data = (void *)(page + (start_data - start_code));
    data->entry = (uint64_t)processor_entry;
    data->page_tables = cr3;
    data->cr0 = cr0;
    data->cr4 = cr4;
    /* The other bits can need a mode that is not on yet. */
    data->first_cr4 = CR4_PHYSICAL_EXTENSION | (cr4 & CR4_FIVE_LEVELS);
    data->efer = read_msr(MSR_EFER) & ~EFER_LONG_MODE_ACTIVE;
    data->protected_address += (uint64_t)page;
    data->long_address += (uint64_t)page;
    data->gdt_address += (uint64_t)page;

    set_executable(page, 1, true);
    return (uint64_t)page;
}

void processors_finish(void)
{
    set_executable(low_page(), 1, false);
}

struct processor *processor_new(void)
{
    struct processor *new = pages_alloc(STACK_PAGES);

    if (!new)
        return NULL;
    new->stack_top = (uint8_t *)new + STACK_PAGES * PAGE_SIZE;
    new->running = false;
    new->tables = cpu_tables_new();
    if (!new->tables) {
        pages_free(new, STACK_PAGES);
        return NULL;
    }
    return new;
}

/* Runs on the new processor. Nothing in the kernel is made for being used by two at the same
 * time, so it does not go on from here. */
void processor_main(struct processor *processor)
{
    cpu_use_tables(processor->tables);
    processor->running = true;
    cpu_halt();
}
