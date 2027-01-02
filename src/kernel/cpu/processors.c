/* The other processors: what they need before they can run code of the kernel.
 *
 * kernel/drivers/processors.fs finds and starts them, one after the other. Each then sets up its own
 * tables, and sleeps until that file gives it a word to run. It can also ask all of them to
 * help with the same work, which those do that have nothing else to do.
 *
 * Tasks can also visit them: see forth/task.c. */
#include <stddef.h>
#include <string.h>

#include "cpu/cpu.h"
#include "cpu/processors.h"
#include "forth/internal.h"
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
_Static_assert(offsetof(struct processor, thrown) == 96, "layout");
_Static_assert(offsetof(struct processor, task) == 112, "layout");
_Static_assert(offsetof(struct processor, visitor) == 120, "layout");
_Static_assert(offsetof(struct processor, busy) == 152, "layout");
_Static_assert(offsetof(struct processor, recall) == 128, "layout");
_Static_assert(offsetof(struct processor, stop) == 129, "layout");
_Static_assert(offsetof(struct processor, since) == 136, "layout");

/* The first page of the memory. The task is never one of those that get turns. */
struct first_page {
    struct processor processor;
    struct task task;
    uint64_t *kernel_sp;        /* of the processor itself, while it has a visitor */
};
_Static_assert(sizeof(struct first_page) <= PAGE_SIZE, "layout");

/* processors.asm */
#define START_CODE extern __attribute__((visibility("hidden"))) const uint8_t
START_CODE start_code[], start_data[], start_code_end[];
void processor_entry(void);
void processor_main(struct processor *processor);

/* The one that is being started */
struct processor *starting_processor;
struct processor *first_other;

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
    struct first_page *page = (void *)pages;
    struct processor *new = &page->processor;

    memset(page, 0, sizeof(*page));
    page->task.base = 10;
    /* so that DEPTH works */
    page->task.sp = page->task.stack_base = (cell *)(pages + DATA_END * PAGE_SIZE);
    *new = (struct processor){
        .stack_top = pages + (STACK + STACK_PAGES) * PAGE_SIZE,
        .data_top = pages + DATA_END * PAGE_SIZE,
        .return_top = pages + RETURN_END * PAGE_SIZE,
        .tables = tables, .self = new, .task = &page->task,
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

    struct processor *new = prepare(pages, tables);
    new->next = first_other;
    return first_other = new;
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
    p->visitor = NULL;
    p->busy_since = 0;
    p->task = &((struct first_page *)p)->task;
}

/* Forgets addresses that the first processor has mapped differently since. */
static void forget_translations(void)
{
    uint64_t cr3;

    __asm__ volatile("mov %%cr3, %0; mov %0, %%cr3" : "=r"(cr3) : : "memory");
}

/* The first processor may be waiting for this one. */
void processors_wake_first(void)
{
    apic_send(first_id, VECTOR_WAKE);
}

static void finish(struct processor *p)
{
    p->work = NULL;
    processors_wake_first();
}

/* From then on, the first processor can go on with the task. */
static void end_visit(struct processor *p)
{
    struct task *t = p->visitor;

    interrupts_off();
    p->task = &((struct first_page *)p)->task;
    p->recall = p->stop = false;
    __atomic_store_n(&t->away, NULL, __ATOMIC_RELEASE);
    p->visitor = NULL;
    processors_wake_first();
}

/* Runs the task on its own kernel stack, until go_home() switches back. Interrupts are on, so that it can be
 * stopped in machine code. */
static void receive(struct processor *p)
{
    p->task = p->visitor;
    interrupts_on();
    switch_stack(&((struct first_page *)p)->kernel_sp, p->visitor->kernel_sp);
    end_visit(p);
}

static struct processor *this_processor(void)
{
    struct processor *p;

    __asm__("mov %%gs:%c1, %0" : "=r"(p) : "i"(offsetof(struct processor, self)));
    return p;
}

struct task *current_task(void)
{
    return on_other_processor() ? this_processor()->task : task;
}

bool go_home(void)
{
    struct processor *p = this_processor();

    if (!p->visitor)
        return false;
    switch_stack(&p->visitor->kernel_sp, ((struct first_page *)p)->kernel_sp);
    task_came_home();
    return true;
}

static _Noreturn void work(struct processor *p)
{
    for (;;) {
        interrupts_off();
        if (p->busy_since)
            p->busy += cycles() - p->busy_since;
        p->busy_since = 0;
        while (!p->work && !p->visitor) {
            wait_for_interrupt();
            interrupts_off();
        }
        p->busy_since = cycles();
        forget_translations();
        if (p->visitor) {
            receive(p);
            continue;
        }
        /* A request for the last visitor can have come just after that had gone. */
        p->recall = p->stop = false;
        p->task->base = 10;     /* whatever the work before has set */
        p->sp = execute_elsewhere(p->work, p->sp, p->return_top);
        finish(p);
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

    if (p->visitor) {
        task_fails(p->visitor, vector, address);
        end_visit(p);
    } else {
        processor_note_error(p, vector, address);
        finish(p);
    }
    work(p);
}

_Noreturn void processor_fail(const char *message, int64_t length, int64_t code)
{
    struct processor *p = this_processor();     /* This also works in user mode. */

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
    cpu_set_recovery(p->tables, recover, p, p->stack_top, &p->stop);
    cpu_use_tables(p->tables);
    cpu_mark_other();
    apic_init_other();
    p->id = apic_id();
    p->running = true;
    work(p);
}
