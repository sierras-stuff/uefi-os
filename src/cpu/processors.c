/* The other processors: what they need before they can run code of the kernel.
 *
 * drivers/processors.fs finds and starts them, one after the other. Each then sets up its own
 * tables, and sleeps until that file gives it machine code to run. It can also ask all of them to
 * help with the same work, which those do that have nothing else to do. */
#include <stddef.h>
#include <string.h>

#include "cpu/cpu.h"
#include "cpu/processors.h"
#include "memory/memory.h"
#include "memory/paging.h"
#include "platform/apic.h"

#define CR4_PHYSICAL_EXTENSION (1u << 5)
#define CR4_FIVE_LEVELS        (1u << 12)
#define MSR_EFER               0xc0000080
#define EFER_LONG_MODE_ACTIVE  (1u << 10)

/* The memory of a processor begins with struct processor. After that come its stack and the data
 * stack of Forth, each between two pages that cause a fault. */
enum {
    STACK_GUARD = 1,
    STACK = 2,
    STACK_PAGES = 4,
    DATA_GUARD = STACK + STACK_PAGES,
    DATA_STACK,
    END_GUARD,
    PROCESSOR_PAGES,
};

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

/* Offsets are repeated in drivers/processors.fs. The first processor sets code to start work, and
 * the other one sets it to NULL when it is done. */
struct processor {
    void *stack_top;            /* processors.asm expects it here. */
    volatile bool running;
    struct cpu_tables *tables;
    void *volatile code;
    void *volatile sp;          /* of the data stack, before and after the work */
    const char *volatile error; /* What went wrong, or NULL */
    volatile uint64_t address;  /* For page faults */
    void *word;                 /* Only for processors.fs: what it has to do, or 0 */
    void *data_top;             /* Where the data stack is empty */
};
_Static_assert(offsetof(struct processor, running) == 8, "layout");
_Static_assert(offsetof(struct processor, data_top) == 64, "layout");

/* processors.asm */
#define START_CODE extern __attribute__((visibility("hidden"))) const uint8_t
START_CODE start_code[], start_data[], start_code_end[];
void processor_entry(void);
void *run_code(void *code, void *sp);
void processor_main(struct processor *processor);

/* The one that is being started */
struct processor *starting_processor;

/* The code for the work that they do together, and how often it was asked for. It must return at
 * once when nothing is left to do, since a processor may come late. */
void *volatile shared_code;
volatile uint64_t shared_requests;

static uint64_t first_id;       /* The number of the first processor */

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

    first_id = apic_id();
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
    uint8_t *pages = pages_alloc(PROCESSOR_PAGES);
    struct processor *new = (void *)pages;

    if (!new)
        return NULL;
    *new = (struct processor){
        .stack_top = pages + (STACK + STACK_PAGES) * PAGE_SIZE,
        .data_top = pages + END_GUARD * PAGE_SIZE,
        .tables = cpu_tables_new(),
    };
    if (!new->tables) {
        pages_free(pages, PROCESSOR_PAGES);
        return NULL;
    }
    unmap_page(pages + STACK_GUARD * PAGE_SIZE);
    unmap_page(pages + DATA_GUARD * PAGE_SIZE);
    unmap_page(pages + END_GUARD * PAGE_SIZE);
    return new;
}

void processor_reset(struct processor *p)
{
    cpu_reset_tables(p->tables);
    p->running = false;
    p->code = p->word = NULL;
}

/* Forgets addresses that the first processor has mapped differently since. */
static void forget_translations(void)
{
    uint64_t cr3;

    __asm__ volatile("mov %%cr3, %0; mov %0, %%cr3" : "=r"(cr3) : : "memory");
}

/* The first processor may be waiting for this one. */
static void finish(struct processor *p)
{
    p->code = NULL;
    apic_send(first_id, VECTOR_WAKE);
}

static _Noreturn void work(struct processor *p)
{
    uint64_t seen = shared_requests;

    for (;;) {
        interrupts_off();
        while (!p->code && shared_requests == seen) {
            wait_for_interrupt();
            interrupts_off();
        }
        forget_translations();
        if (p->code) {
            p->sp = run_code(p->code, p->sp);
            finish(p);
        } else {
            seen = shared_requests;
            /* There is no data stack, as that can have results which nobody has taken yet. */
            run_code(shared_code, NULL);
        }
    }
}

/* The work caused an exception. */
static void recover(void *argument, uint64_t vector, uint64_t address)
{
    struct processor *p = argument;

    p->address = vector == VECTOR_PAGE_FAULT ? address : 0;
    p->error = vector == VECTOR_CALL ? "call of a word that is written in Forth"
                                     : cpu_exception_name(vector);
    finish(p);
    work(p);
}

/* Runs on the new processor. Nothing in the kernel is made for being used by two at the same
 * time, so it must not call anything that the first one could be using. */
void processor_main(struct processor *p)
{
    cpu_set_recovery(p->tables, recover, p, p->stack_top);
    cpu_use_tables(p->tables);
    __asm__ volatile("mov %0, %%fs" : : "r"(OTHER_PROCESSOR_MARK));
    apic_init_other();
    p->running = true;
    work(p);
}
