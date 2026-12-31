/* The other processors: what they need before they can run code of the kernel.
 *
 * kernel/drivers/processors.fs finds and starts them, one after the other. Each then sets up its own
 * tables, and sleeps until that file gives it a word to run. It can also ask all of them to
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


/* The memory of a processor begins with struct processor. After that come its stack and the two
 * stacks of Forth, each between two pages that cause a fault. kernel/drivers/processors.fs knows how long
 * they are. */
enum {
    STACK_PAGES = 4,
    STACK_GUARD = 1,
    STACK,
    STACK_END = STACK + STACK_PAGES,
    DATA_STACK,
    DATA_END = DATA_STACK + STACK_PAGES,
    RETURN_GUARD,
    RETURN_STACK,
    RETURN_END = RETURN_STACK + STACK_PAGES,
    PROCESSOR_PAGES,
};
static const struct { int page; const char *error; } guards[] = {
    { STACK_GUARD, "kernel stack overflow" },
    { STACK_END, "stack overflow" },
    { DATA_END, "stack underflow" },
    { RETURN_GUARD, "return stack overflow" },
    { RETURN_END, "return stack underflow" },
};
enum { GUARDS = sizeof(guards) / sizeof(guards[0]) };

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

_Static_assert(offsetof(struct processor, running) == 8, "layout");
_Static_assert(offsetof(struct processor, rp) == 80, "layout");
_Static_assert(offsetof(struct processor, thrown) == 96, "layout");

/* processors.asm */
#define START_CODE extern __attribute__((visibility("hidden"))) const uint8_t
START_CODE start_code[], start_data[], start_code_end[];
void processor_entry(void);
void processor_main(struct processor *processor);

/* The one that is being started */
struct processor *starting_processor;

/* The word for the work that they do together, and how often it was asked for. It must return at
 * once when nothing is left to do, since a processor may come late. */
struct word *volatile shared_word;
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

uint64_t helper_stack_top(const struct processor *helper)
{
    return (uint64_t)helper + STACK_END * PAGE_SIZE;
}

static struct processor *prepare(uint8_t *pages, struct cpu_tables *tables)
{
    struct processor *new = (void *)pages;

    *new = (struct processor){
        .stack_top = pages + (STACK + STACK_PAGES) * PAGE_SIZE,
        .data_top = pages + DATA_END * PAGE_SIZE,
        .return_top = pages + RETURN_END * PAGE_SIZE,
        .tables = tables, .self = new,
    };
    return new;
}

struct processor *processor_new(void)
{
    uint8_t *pages = pages_alloc(PROCESSOR_PAGES);
    struct cpu_tables *tables = pages ? cpu_tables_new() : NULL;

    if (!tables) {
        if (pages)
            pages_free(pages, PROCESSOR_PAGES);
        return NULL;
    }
    for (int i = 0; i < GUARDS; i++)
        unmap_page(pages + guards[i].page * PAGE_SIZE);
    return prepare(pages, tables);
}

/* Its address is the same in the space, which frees it at the end. */
struct processor *helper_new(uint64_t *space)
{
    uint8_t *pages = space_pages(space, PROCESSOR_PAGES, SPACE_OWN);
    struct processor *new;

    if (!pages)
        return NULL;
    for (int i = 0; i < GUARDS; i++) {
        uint8_t *guard = pages + guards[i].page * PAGE_SIZE;
        space_map(space, guard, guard, 1, SPACE_GUARD);
    }
    new = prepare(pages, NULL);
    new->running = true;
    return new;
}

void processor_reset(struct processor *p)
{
    cpu_reset_tables(p->tables);
    p->running = false;
    p->work = p->word = NULL;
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
    p->work = NULL;
    apic_send(first_id, VECTOR_WAKE);
}

static _Noreturn void work(struct processor *p)
{
    uint64_t seen = shared_requests;

    for (;;) {
        interrupts_off();
        while (!p->work && shared_requests == seen) {
            wait_for_interrupt();
            interrupts_off();
        }
        forget_translations();
        if (p->work) {
            p->sp = execute_elsewhere(p->work, p->sp, p->return_top);
            finish(p);
        } else {
            seen = shared_requests;
            /* It gets no stacks, as they can have results that nobody has taken yet. So this has
             * to be machine code. */
            execute_elsewhere(shared_word, NULL, NULL);
        }
    }
}

static const char *error_for(const struct processor *p, uint64_t vector, uint64_t address)
{
    if (vector == VECTOR_PAGE_FAULT)
        for (int i = 0; i < GUARDS; i++)
            if (address / PAGE_SIZE == (uint64_t)p / PAGE_SIZE + guards[i].page)
                return guards[i].error;
    return cpu_exception_name(vector);
}

/* The work caused an exception, or cannot go on. With VECTOR_CALL, the address is the word that
 * cannot run here, unless processor_fail() has said what is wrong. */
void processor_note_error(struct processor *p, uint64_t vector, uint64_t address)
{
    if (!p->error) {
        p->address = vector == VECTOR_CALL || vector == VECTOR_PAGE_FAULT ? address : 0;
        p->error_length = 0;
        if (vector != VECTOR_CALL) {
            const char *error = error_for(p, vector, address);

            if (error != cpu_exception_name(vector))
                p->address = 0;
            p->error_length = strlen(error);
            p->error = error;
        } else {
            p->error = "";
        }
    }
}

static void recover(void *argument, uint64_t vector, uint64_t address)
{
    struct processor *p = argument;

    processor_note_error(p, vector, address);
    finish(p);
    work(p);
}

_Noreturn void processor_fail(const char *message, int64_t length, int64_t code)
{
    struct processor *p;

    /* This also works in user mode. */
    __asm__("mov %%gs:%c1, %0" : "=r"(p) : "i"(offsetof(struct processor, self)));
    p->address = 0;
    p->thrown = code;
    p->error_length = length;
    p->error = message;
    /* Goes to recover(), or in a process to attend_helper(). */
    __asm__ volatile("int %0" : : "i"(VECTOR_CALL));
    __builtin_unreachable();
}

/* Runs on the new processor. Nothing in the kernel is made for being used by two at the same
 * time, so it must not call anything that the first one could be using. */
void processor_main(struct processor *p)
{
    use_combined_writes();
    cpu_set_recovery(p->tables, recover, p, p->stack_top);
    cpu_use_tables(p->tables);
    cpu_mark_other();
    apic_init_other();
    p->running = true;
    work(p);
}
