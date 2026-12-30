/* Tasks: several words that run in turns.
 *
 * A task only stops for another one when it asks for that with PAUSE, so nothing
 * here needs locks. Each has stacks of its own. What they share is mainly the
 * dictionary, where dictionary.c and forget.c refuse what would disturb the
 * unfinished definition of another task. */
#include "cpu/cpu.h"
#include "display/console.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum {
    KERNEL_STACK_PAGES = 16,
    STACK_PAGES = 4,
    /* Each stack is between two pages that cause a fault. */
    BOTH_STACKS_PAGES = 2 * (STACK_PAGES + 2),
    TASK_PAGES = 1 + KERNEL_STACK_PAGES + 2 + BOTH_STACKS_PAGES,
    SAVED_REGISTERS = 6,        /* by switch_stack */
};

/* entry.asm */
extern __attribute__((visibility("hidden"))) uint8_t stack_guard[], stack_top[];

/* The first one has the prompt or the desktop, on the stack that the kernel
 * started with. */
struct task main_task = {
    .base = 10, .current_list = &root_list,
    .stack_guard = stack_guard, .stack_top = stack_top, .next = &main_task,
};
struct task *task = &main_task;

/* This one has ended, but was still using its stack then. The next task frees
 * it. */
static struct task *ended;

/* Sets up a stack at the start of some pages, and moves past it. */
static uint8_t *make_stack(uint8_t **pages, cell size)
{
    uint8_t *limit = *pages + PAGE_SIZE;

    unmap_page(*pages);
    unmap_page(limit + size * PAGE_SIZE);
    *pages = limit + (size + 1) * PAGE_SIZE;
    return limit;
}

static void make_forth_stacks(struct task *t, uint8_t *pages)
{
    t->stack_limit = (cell *)make_stack(&pages, STACK_PAGES);
    t->return_limit = (cell *)make_stack(&pages, STACK_PAGES);
    t->sp = t->stack_base = t->stack_limit + STACK_PAGES * PAGE_SIZE / sizeof(cell);
    t->rp = t->return_base = t->return_limit + STACK_PAGES * PAGE_SIZE / sizeof(cell);
}

void tasks_init(void)
{
    make_forth_stacks(&main_task, require_pages(BOTH_STACKS_PAGES));
}

static void free_task(struct task *t)
{
    /* Whoever gets the pages next has to be able to use all of them. */
    set_executable(t, TASK_PAGES, false);
    pages_free(t, TASK_PAGES);
}

static void free_ended(void)
{
    if (ended)
        free_task(ended);
    ended = NULL;
}

/* Goes on with another task. Returns when it is the turn of this one again. */
static void switch_to(struct task *next)
{
    struct task *old = task;

    if (next == old)
        return;
    task = next;
    cpu_set_stack_guard(next->stack_guard);
    switch_stack(&old->kernel_sp, next->kernel_sp);
    free_ended();
}

static void take_out(struct task *t)
{
    struct task *before = t;

    while (before->next != t)
        before = before->next;
    before->next = t->next;
}

_Noreturn void end_task(void)
{
    forget_unfinished_definition(task);
    take_out(task);
    ended = task;
    switch_to(task->next);
    panic("a task went on after its end");
}

/* The first thing that a new task runs, on its own stack */
static _Noreturn void run_task(void)
{
    free_ended();
    execute(task->word);
    end_task();
}

/* START-TASK ( xt -- task ) makes a task. Its turn comes after all others. */
WORD(w_start_task)
{
    struct word *w = (struct word *)pop();
    uint8_t *pages = pages_alloc(TASK_PAGES);

    if (!pages)
        fail("there is not enough memory for another task");

    struct task *t = (struct task *)pages;
    *t = (struct task){
        .base = 10, .current_list = task->current_list, .word = w, .next = task,
    };
    pages += PAGE_SIZE;
    t->stack_guard = pages;
    t->stack_top = make_stack(&pages, KERNEL_STACK_PAGES) +
                   KERNEL_STACK_PAGES * PAGE_SIZE;
    make_forth_stacks(t, pages);

    /* What switch_stack expects: registers, and where to go on. A function
     * starts with the stack 8 bytes below a multiple of 16. */
    uint64_t *top = (uint64_t *)t->stack_top;
    *--top = 0;
    *--top = (uint64_t)run_task;
    for (int i = 0; i < SAVED_REGISTERS; i++)
        *--top = 0;
    t->kernel_sp = top;

    struct task *last = task;
    while (last->next != task)
        last = last->next;
    last->next = t;
    push((cell)t);
}

/* PAUSE ( -- ) gives each other task a turn. */
WORD(w_pause)
{
    switch_to(task->next);
}

/* STOP-TASK ( task -- ) */
WORD(w_stop_task)
{
    struct task *t = (struct task *)pop();

    if (t == &main_task)
        fail("the first task cannot be stopped");
    if (t == task)
        end_task();
    /* The address may be an old one, so look for it before using it. */
    for (struct task *other = task->next; other != task; other = other->next)
        if (other == t) {
            forget_unfinished_definition(t);
            take_out(t);
            free_task(t);
            return;
        }
    fail("there is no such task");
}

/* TASKS ( -- ) shows them, in the order of their turns. */
WORD(w_tasks)
{
    struct task *t = task;

    do {
        kprintf("\n$%lx: ", (uint64_t)t);
        if (t->word)
            print(t->word->name, t->word->length);
        else
            kprintf("the first task");
        if (t == task)
            kprintf(" (running)");
        t = t->next;
    } while (t != task);
    kprintf("\n");
}
