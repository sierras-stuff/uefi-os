/* Tasks: several words that run in turns.
 *
 * Every millisecond it is the turn of the next one, but only between two words of
 * a definition. So a word in assembly or C is never interrupted by another task,
 * and needs no locks. Words in Forth that share variables begin with ALONE, which
 * prevents switching until they are done.
 *
 * Each task has stacks of its own. In the dictionary, which they share, only one
 * at a time can add to a wordlist. */
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"
#include "platform/apic.h"

enum {
    KERNEL_STACK_PAGES = 16,
    STACK_PAGES = 4,
    /* Each stack is between two pages that cause a fault. */
    BOTH_STACKS_PAGES = 2 * (STACK_PAGES + 2),
    TASK_PAGES = 1 + KERNEL_STACK_PAGES + 2 + BOTH_STACKS_PAGES,
    SAVED_REGISTERS = 6,        /* by switch_stack */
    PATIENCE_MS = 500,
};

/* entry.asm */
extern __attribute__((visibility("hidden"))) uint8_t stack_guard[], stack_top[];

/* The first one runs what the user enters, on the stack that the kernel started
 * with. */
struct task main_task = {
    .base = 10, .current_list = &root_list,
    .order = { main_task.few_lists, 1, FEW_LISTS }, .few_lists = { &root_list },
    .stack_guard = stack_guard, .stack_top = stack_top, .next = &main_task,
};
struct task *task = &main_task;
struct task *key_task = &main_task;
struct task *ui_task;

/* This one has ended, but was still using its stack then. The next task frees
 * it. */
static struct task *ended;

volatile bool attention;

bool turn_owed;

volatile bool stop_running;

volatile bool input_interrupted;
volatile cell input_takes_control_c;

/* Ctrl-C is for the first task, which has the prompt. Another one is stopped only
 * if it does not let the first one run, as with a loop in machine code. */
static void every_millisecond(void)
{
    static unsigned ignored;    /* for how long */

    attention = true;
    if (!input_interrupted || task == &main_task)
        ignored = 0;
    else
        ignored++;
    /* Words in machine code stop at once, also those that the system itself uses. */
    stop_running = input_interrupted && !task->undisturbed &&
                   (task == &main_task || ignored > PATIENCE_MS);
}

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

/* Words that run in interrupts need stacks, but are not a task that gets turns: they borrow
 * the turn of the one that they interrupt. That one can be anywhere, also in machine code that
 * uses the registers of Forth for something else. */
static struct task interrupt_task = { .base = 10, .next = &interrupt_task };
struct word *interrupt_word;

static void run_interrupt_word(unsigned vector)
{
    struct task *interrupted = task;
    bool old_attention = attention, old_owed = turn_owed, old_stop = stop_running;

    /* These are about the interrupted task. Without them, nothing gets in between, as
     * interrupts are off. */
    attention = turn_owed = stop_running = false;
    task = &interrupt_task;
    push(vector - VECTOR_IRQ);
    execute(interrupt_word);
    task = interrupted;
    attention = old_attention;
    turn_owed = old_owed;
    stop_running = old_stop;
}

cell connect_interrupt(cell irq)
{
    cpu_set_interrupt_handler(VECTOR_IRQ + irq, run_interrupt_word);
    return VECTOR_IRQ + irq;
}

bool in_interrupt(void)
{
    return task == &interrupt_task;
}

void tasks_init(void)
{
    make_forth_stacks(&main_task, require_pages(BOTH_STACKS_PAGES));
    make_forth_stacks(&interrupt_task, require_pages(BOTH_STACKS_PAGES));
    interrupt_task.alone = interrupt_task.undisturbed = 1;
    timer_connect(every_millisecond);
}

static void free_task(struct task *t)
{
    /* The next owner of the pages has to be able to use all of them. */
    free_order(&t->order);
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
    stop_running = turn_owed = false;   /* They were about the other one. */
    cpu_set_stack_guard(next->stack_guard);
    switch_stack(&old->kernel_sp, next->kernel_sp);
    free_ended();
}

/* The first task comes before all others if it has to react to Ctrl-C. */
static struct task *next_task(void)
{
    return input_interrupted ? &main_task : task->next;
}

void attend(void)
{
    attention = false;
    check_interrupted();
    if (task->alone)
        turn_owed = true;
    else
        switch_to(next_task());
}

void wait_turn(void)
{
    static unsigned turns;      /* in a row in which all of them waited */
    unsigned count = 1;
    bool all_wait = true;

    if (task->alone || task->next == task) {
        wait_for_interrupt();
        return;
    }
    for (struct task *t = task->next; t != task; t = t->next) {
        count++;
        all_wait = all_wait && t->waiting;
    }
    /* Once all of them have checked without success, only an interrupt can change something. */
    turns = all_wait ? turns + 1 : 0;
    if (turns >= count) {
        turns = 0;
        wait_for_interrupt();
    }
    task->waiting = true;
    switch_to(next_task());
    task->waiting = false;
}

static void take_out(struct task *t)
{
    struct task *before = t;

    while (before->next != t)
        before = before->next;
    before->next = t->next;
    for (struct wordlist *l = NULL; (l = next_wordlist(l));)
        if (l->writer == t)
            l->writer = NULL;
    if (key_task == t)
        key_task = &main_task;
    if (ui_task == t)
        ui_task = NULL;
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
        .order = { t->few_lists, 0, FEW_LISTS },
    };
    if (!copy_order(&t->order, &task->order)) {
        pages_free(pages, TASK_PAGES);
        fail("there is not enough memory for another task");
    }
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

/* PAUSE ( -- ) gives the others their turn now. */
WORD(w_pause)
{
    if (!task->alone)
        switch_to(next_task());
}

/* WAIT-TURN ( -- ) lets others run. Call it until what this task waits for has
 * happened. */
WORD(w_wait_turn) { wait_turn(); }

static bool task_exists(const struct task *t)
{
    const struct task *other = task;

    do
        if (other == t)
            return true;
    while ((other = other->next) != task);
    return false;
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
    if (!task_exists(t))
        fail("there is no such task");
    forget_unfinished_definition(t);
    take_out(t);
    free_task(t);
}
