/* Tasks: several words that run in turns.
 *
 * Every millisecond it is the turn of the next one, but only between two words of
 * a definition. So a word in assembly or C is never interrupted by another task,
 * and needs no locks. Words in Forth that share variables begin with ALONE, which
 * prevents switching until they are done.
 *
 * Each task has stacks of its own. In the dictionary, which they share, only one
 * at a time can add to a wordlist.
 *
 * All of this happens on the first processor, and so do most words of the system, as they have no locks. But
 * a task that only calculates can go on elsewhere. If its turn ends in a definition of the user, and another
 * processor is free, that one takes over its stacks and runs it, without turns. The interpreter there
 * calls go_home() before any word that needs the first processor. Then the task waits for its turn here, and
 * goes on with that word. It does the same when it is called back, for example because a process needs a
 * processor. */
#include <string.h>

#include "cpu/cpu.h"
#include "cpu/processors.h"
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
    IDLE_STACK_PAGES = 4,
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

/* This one goes to another processor, but was still using its stack here then. */
static struct task *leaving;

/* Until this time, processes need all other processors. schedule.fs sets it. */
cell processors_wanted;

volatile bool attention;

bool turn_owed;

volatile bool stop_running;

volatile bool input_interrupted;
volatile cell input_takes_control_c;

/* Asks a task to come home from another processor, if it still is there. A request can get lost if it comes
 * just before machine code begins, so this has to be repeated until it is here. */
static void call_back(struct task *t, bool stop)
{
    struct processor *p = t->away;

    if (!p)
        return;
    p->recall = true;
    p->stop = stop;
    apic_send(p->id, VECTOR_WAKE);
}

/* TASKS-BRING-HOME ( -- flag ) waits until no task is on another processor, and returns false if one does not come, as it
 * is in long machine code. While the caller is ALONE, none can leave again. */
bool tasks_bring_home(void)
{
    enum { HOME_MS = 100 };
    uint64_t end = uptime_ms() + HOME_MS;

    for (struct task *t = task->next; t != task; t = t->next)
        while (t->away) {
            call_back(t, false);
            if (uptime_ms() > end)
                return false;
        }
    return true;
}

/* Ctrl-C is for the first task, which has the prompt. Another one is stopped only
 * if it does not let the first one run, as with a loop in machine code. */
static void every_millisecond(void)
{
    static unsigned ignored;    /* for how long */

    if (input_interrupted && main_task.away)
        call_back(&main_task, true);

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

/* What switch_stack expects: registers, and where to go on. A function starts with the stack 8 bytes below
 * a multiple of 16. */
static uint64_t *start_at(void *stack_end, void (*function)(void))
{
    uint64_t *top = stack_end;

    *--top = 0;
    *--top = (uint64_t)function;
    for (int i = 0; i < SAVED_REGISTERS; i++)
        *--top = 0;
    return top;
}

/* How long the first processor has had nothing to do, in cycles, and since when that is so now, or 0. usage.fs
 * reads these. */
volatile uint64_t idle_time[2];

/* Whoever calls this has looked for work, and looks again afterwards. An interrupt in between, such as that of a processor
 * whose process has stopped, would not wake this one any more. So this returns at once after one. */
static void idle(void)
{
    interrupts_off();
    if (interrupt_seen) {
        interrupt_seen = false;
        interrupts_on();
        return;
    }
    idle_time[1] = cycles();
    wait_for_interrupt();
    interrupt_seen = false;             /* The caller has not looked yet. */
    idle_time[0] += cycles() - idle_time[1];
    idle_time[1] = 0;
}

static _Noreturn void run_idle(void);

/* Runs when all tasks are on other processors. It is not in the ring. */
static struct task idle_task = { .base = 10, .next = &main_task };

void tasks_init(void)
{
    uint8_t *pages = require_pages(IDLE_STACK_PAGES + 2);

    idle_task.stack_guard = pages;
    idle_task.stack_top = make_stack(&pages, IDLE_STACK_PAGES) + IDLE_STACK_PAGES * PAGE_SIZE;
    idle_task.kernel_sp = start_at(idle_task.stack_top, run_idle);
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

/* Has to come after each switch, when nothing uses the stack of the last task any more. */
static void finish_switch(void)
{
    if (ended)
        free_task(ended);
    ended = NULL;
    if (leaving) {
        struct processor *p = leaving->away;

        p->recall = p->stop = false;
        p->since = uptime_ms();
        __atomic_store_n(&p->visitor, leaving, __ATOMIC_RELEASE);
        apic_send(p->id, VECTOR_WAKE);
    }
    leaving = NULL;
}

/* ---- After an exception on another processor */

void task_fails(struct task *t, uint64_t vector, uint64_t address)
{
    bool page_fault = vector == VECTOR_PAGE_FAULT;
    bool overflow = page_fault && address / PAGE_SIZE == (uint64_t)t->stack_guard / PAGE_SIZE;

    t->fault = (struct fault){
        .name = overflow ? "kernel stack overflow" : vector == VECTOR_WAKE ? "stopped" : cpu_exception_name(vector),
        .is_page_fault = page_fault && !overflow, .address = address,
    };
    t->failed = true;
}

/* As the fault handler does, this runs on a stack of its own, and leaves what is on that of the task. */
static _Noreturn void report_fault(void)
{
    finish_switch();
    cpu_set_fault_handler(NULL);
    on_fault(&task->fault);
}

static uint64_t *where_to_go_on(struct task *t)
{
    if (!t->failed)
        return t->kernel_sp;
    t->failed = false;
    return start_at(recovery_stack + sizeof(recovery_stack), report_fault);
}

/* ---- Switching */

/* Goes on with another task. Returns when it is the turn of this one again. */
static void switch_to(struct task *next)
{
    struct task *old = task;

    if (next == old)
        return;
    task = next;
    stop_running = turn_owed = false;   /* They were about the other one. */
    cpu_set_stack_guard(next->stack_guard);
    switch_stack(&old->kernel_sp, where_to_go_on(next));
    if (!on_other_processor())
        finish_switch();
}

/* The first task comes before all others if it has to react to Ctrl-C. If no other can go on here, this is the
 * running one. */
static struct task *next_task(void)
{
    struct task *first = task->next, *t = first;

    if (input_interrupted && !main_task.away)
        return &main_task;
    do
        if (!t->away)
            return t;
    while ((t = t->next) != first);
    return &idle_task;
}

static _Noreturn void run_idle(void)
{
    finish_switch();
    for (;;) {
        struct task *next = next_task();

        if (next == &idle_task)
            idle();
        else
            switch_to(next);
    }
}

/* A processor that could take the running task. */
static struct processor *processor_for_task(void)
{
    if (user_mode || uptime_ms() < (uint64_t)processors_wanted || !is_from_user(task->ip))
        return NULL;
    for (struct processor *p = first_other; p; p = p->next)
        if (p->running && !p->work && !p->word && !p->visitor)
            return p;
    return NULL;
}

void task_came_home(void)
{
    finish_switch();
    check_interrupted();
}

void attend(void)
{
    attention = false;
    check_interrupted();
    if (task->alone) {
        turn_owed = true;
        return;
    }

    struct processor *p = processor_for_task();
    if (p) {
        leaving = task;
        task->away = p;
    }
    switch_to(next_task());             /* This may return on the other processor. */
}

void wait_turn(void)
{
    static unsigned turns;      /* in a row in which all of them waited */
    unsigned count = 1;
    bool all_wait = true;

    if (task->alone || task->next == task) {
        idle();
        return;
    }
    for (struct task *t = task->next; t != task; t = t->next) {
        count++;
        all_wait = all_wait && (t->waiting || t->away);
    }
    /* Once all of them have checked without success, only an interrupt can change something. */
    turns = all_wait ? turns + 1 : 0;
    if (turns >= count) {
        turns = 0;
        idle();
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
    switch_to(next_task());
    panic("a task went on after its end");
}

/* The first thing that a new task runs, on its own stack */
static _Noreturn void run_task(void)
{
    finish_switch();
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

    t->kernel_sp = start_at(t->stack_top, run_task);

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
    while (t->away)
        call_back(t, true);
    forget_unfinished_definition(t);
    take_out(t);
    free_task(t);
}
