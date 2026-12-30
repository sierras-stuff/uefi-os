/* Processes: Forth in user mode, where the CPU keeps it from disturbing the kernel.
 *
 * A process has a copy of the whole dictionary and of the kernel's variables, at the same
 * addresses, so words work there as they are. Whatever it changes is its own copy. Only
 * the kernel can reach the rest: the screen, files, keys. A process calls it for that with
 * the words that processes.fs lists.
 *
 * It is not a task. A task of the kernel runs a word in it, and waits until that is done. */
#include <string.h>

#include "cpu/cpu.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum { STACK_PAGES = 4, MOST_ARGUMENTS = 16, SPARE_PAGES = 4 };
enum { THROW_INTERRUPTED = -28 };       /* errors.c */

/* The order of its stacks */
enum { DATA_STACK, RETURN_STACK, MACHINE_STACK, STACK_COUNT };

struct process {
    struct interrupt_frame frame;
    uint8_t *mail;              /* A page that processes.fs puts texts on */
    struct word *signal_word;   /* What it runs for a signal, or NULL */
    cell ready;                 /* for stop.fs */
    struct process *next;       /* in the list of all */
    uint64_t *space;
    uint8_t *stacks[STACK_COUNT];
    bool busy;
    bool recovering;            /* It has not reported its last exception yet. */
};

/* processes.fs uses these. */
_Static_assert(offsetof(struct process, frame.rbp) == 64, "layout");
_Static_assert(offsetof(struct process, mail) == 176, "layout");
_Static_assert(offsetof(struct process, signal_word) == 184, "layout");
_Static_assert(offsetof(struct process, ready) == 192, "layout");
_Static_assert(offsetof(struct process, next) == 200, "layout");

bool user_mode;

/* The word that carries out calls, or 0. It gets the process and the word called. */
struct word *call_handler;

/* From the oldest to the newest */
struct process *first_process;

/* ---- What runs in user mode */

static cell call_kernel(const struct word *w, cell value)
{
    __asm__ volatile("int %2" : "+D"(w), "+S"(value) : "i"(VECTOR_CALL)
                     : "memory", "cc");
    return value;
}

_Noreturn void leave_process(cell code)
{
    call_kernel(&word_leave_process, code);
    __builtin_unreachable();
}

static _Noreturn void run_in_process(struct word *w)
{
    execute(w);
    leave_process(0);
}

/* ---- The kernel's side */

/* Returns what points to a process in the list, or to the NULL at its end. */
static struct process **link_to(const struct process *p)
{
    struct process **link = &first_process;

    while (*link && *link != p)
        link = &(*link)->next;
    return link;
}

/* The address may be an old one, so look for it before using it. */
static struct process *checked(cell address)
{
    struct process *p = *link_to((const struct process *)address);

    if (!p)
        fail("there is no such process");
    return p;
}

static void copy_out(struct process *p, const void *address, const void *from, cell length)
{
    if (!space_copy(p->space, (uint64_t)address, (void *)from, length, true))
        fail("the process has no such memory");
}

static void copy_in(struct process *p, const void *address, void *to, cell length)
{
    if (!space_copy(p->space, (uint64_t)address, to, length, false))
        fail("the process has no such memory");
}

/* Sets one of the kernel's variables in the copy of a process. */
#define SET(p, variable, value) do { \
        __typeof__(variable) new_value = (value); \
        copy_out(p, (void *)(uint64_t)&(variable), (void *)(uint64_t)&new_value, \
                 sizeof(new_value)); \
    } while (0)

static bool copy_dictionary(struct process *p)
{
    for (struct wordlist *l = NULL; (l = next_wordlist(l));) {
        uint8_t *first = (uint8_t *)((uint64_t)l->start & -PAGE_SIZE);
        uint64_t count = (l->here - first + PAGE_SIZE - 1) / PAGE_SIZE + SPARE_PAGES;

        for (uint64_t i = 0; i < count && first + i * PAGE_SIZE < l->end; i++) {
            /* FORGET has freed these. FORTH has more pages than bits, but
             * is never forgotten. */
            if (l != &forth_list && l->freed[i / 64] >> i % 64 & 1)
                continue;
            if (!space_copy_pages(p->space, first + i * PAGE_SIZE, 1))
                return false;
        }
    }
    return true;
}

/* A stack between two pages that cause a fault */
static uint8_t *new_stack(struct process *p)
{
    uint8_t *pages = space_pages(p->space, STACK_PAGES + 2, SPACE_OWN);
    uint8_t *last;

    if (!pages)
        return NULL;
    last = pages + (STACK_PAGES + 1) * PAGE_SIZE;
    space_map(p->space, pages, pages, 1, SPACE_GUARD);
    space_map(p->space, last, last, 1, SPACE_GUARD);
    return pages + PAGE_SIZE;
}

static uint8_t *stack_end(struct process *p, int which)
{
    return p->stacks[which] + STACK_PAGES * PAGE_SIZE;
}

/* The variables that must not be as they are in the kernel */
static void set_variables(struct process *p)
{
    struct task first = {
        .stack_base = (cell *)stack_end(p, DATA_STACK),
        .stack_limit = (cell *)p->stacks[DATA_STACK],
        .return_base = (cell *)stack_end(p, RETURN_STACK),
        .return_limit = (cell *)p->stacks[RETURN_STACK],
        .base = 10, .current_list = task->current_list, .next = &main_task,
    };

    memcpy(first.other_lists, task->other_lists, sizeof(first.other_lists));
    copy_out(p, &main_task, &first, sizeof(first));
    SET(p, user_mode, true);
    SET(p, task, &main_task);
    SET(p, key_task, &main_task);
    SET(p, ui_task, NULL);
    SET(p, attention, false);
    SET(p, turn_owed, false);
    SET(p, stop_running, false);
    SET(p, input_interrupted, false);
}

static bool fill_process(struct process *p)
{
    *p = (struct process){ .space = space_new() };
    if (!p->space || !copy_dictionary(p))
        return false;
    space_map(p->space, code_area, code_area, CODE_AREA_PAGES, SPACE_CODE);
    for (int i = 0; i < STACK_COUNT; i++)
        if (!(p->stacks[i] = new_stack(p)))
            return false;
    p->mail = space_pages(p->space, 1, SPACE_OWN);
    return p->mail;
}

static void free_process(struct process *p)
{
    if (p->space)
        space_free(p->space);
    pages_free(p, 1);
}

/* NEW-PROCESS ( -- process ) */
WORD(w_new_process)
{
    struct process *p = pages_alloc(1);

    if (p && !fill_process(p)) {
        free_process(p);
        p = NULL;
    }
    if (!p)
        fail("there is not enough memory for a process");
    set_variables(p);
    *link_to(NULL) = p;
    push((cell)p);
}

/* END-PROCESS ( process -- ) */
WORD(w_end_process)
{
    struct process *p = checked(pop());

    if (p->busy)
        fail("the process is running");
    *link_to(p) = p->next;
    free_process(p);
}

/* Lets the process handle its exception as the kernel does with its own. */
static void report_exception(struct process *p, const struct user_exit *exit)
{
    uint64_t guard = (uint64_t)p->stacks[MACHINE_STACK] - PAGE_SIZE;
    bool overflow = exit->vector == VECTOR_PAGE_FAULT &&
                    exit->address - guard < PAGE_SIZE;
    struct fault fault = {
        .name = overflow ? "machine stack overflow" :
                exit->vector == VECTOR_PROTECTION ? "that is not allowed in user mode" :
                cpu_exception_name(exit->vector),
        .is_page_fault = exit->vector == VECTOR_PAGE_FAULT && !overflow,
        .address = exit->address,
    };

    /* Without this, a process that has damaged its variables could repeat this forever. */
    if (p->recovering)
        fail("the process cannot go on, not even to report its error");
    p->recovering = true;
    copy_out(p, recovery_stack, &fault, sizeof(fault));
    p->frame = (struct interrupt_frame){
        .rip = (uint64_t)on_fault, .rdi = (uint64_t)recovery_stack,
        .rsp = (uint64_t)(recovery_stack + RECOVERY_STACK_SIZE) - 8,
    };
}

/* Does what the process has asked for. An error there is one of the process. */
static void answer_call(struct process *p)
{
    const struct word *w = (const struct word *)p->frame.rdi;

    if (w == &word_w_report)
        p->recovering = false;
    push((cell)p);
    push((cell)w);
    push((cell)call_handler);
    w_catch();

    cell code = pop();
    if (!code)
        return;
    pop();
    pop();
    if (code == THROW_INTERRUPTED)
        throw(code);
    p->frame.rip = (uint64_t)throw;
    p->frame.rdi = code;
    p->frame.rsp = (p->frame.rsp & -16ul) - 8;
}

/* Goes on until the word has ended. Returns what it has thrown, or 0. It runs under
 * CATCH, so that BUSY does not stay set after an error in here. */
static cell run(struct process *p)
{
    for (;;) {
        struct user_exit exit = cpu_run_user_mode(&p->frame, p->space);

        if (exit.vector == VECTOR_CALL) {
            if (p->frame.rdi == (uint64_t)&word_leave_process)
                return p->frame.rsi;
            answer_call(p);
        } else if (exit.vector < VECTOR_TIMER) {
            report_exception(p, &exit);
        } else {
            check_interrupted();
        }
    }
}

/* (RUN-PROCESS) ( process -- code ) */
WORD(w_go_on) { push(run((struct process *)pop())); }

/* RUN-PROCESS ( i*x in out xt process -- j*x ) runs a word in user mode. IN and OUT are
 * how many numbers it takes and returns. */
WORD(w_run_process)
{
    struct process *p = checked(pop());
    struct word *w = (struct word *)pop();
    ucell out = pop(), in = pop();
    cell numbers[MOST_ARGUMENTS], failed, code = 0;
    struct task first;

    if (in > MOST_ARGUMENTS || out > MOST_ARGUMENTS)
        fail("that is too much for a process");
    if (p->busy)
        fail("the process is running");
    for (ucell i = 0; i < in; i++)
        numbers[i] = pop();

    /* Whatever the last word has left there is of no use to this one. */
    copy_in(p, &main_task, &first, sizeof(first));
    first.sp = (cell *)stack_end(p, DATA_STACK) - in;
    first.rp = (cell *)stack_end(p, RETURN_STACK);
    first.ip = NULL;
    first.catcher = NULL;
    first.alone = first.undisturbed = 0;
    copy_out(p, &main_task, &first, sizeof(first));
    copy_out(p, first.sp, numbers, in * sizeof(cell));

    p->frame = (struct interrupt_frame){
        .rip = (uint64_t)run_in_process, .rdi = (uint64_t)w,
        .rsp = (uint64_t)stack_end(p, MACHINE_STACK) - 8,
    };
    p->recovering = false;
    p->busy = true;
    push((cell)p);
    push((cell)&word_w_go_on);
    w_catch();
    p->busy = false;
    failed = pop();
    if (failed)
        throw(failed);
    code = pop();
    if (code) {
        push(code);
        w_throw();
    }

    copy_in(p, &main_task.sp, &first.sp, sizeof(first.sp));
    copy_in(p, first.sp, numbers, out * sizeof(cell));
    while (out)
        push(numbers[--out]);
}

/* COPY-TO-PROCESS ( from to length process -- ), where TO is an address of the process.
 * It has to be one that the process itself could use. */
WORD(w_copy_to_process)
{
    struct process *p = checked(pop());
    cell length = pop();
    void *to = (void *)pop();

    copy_out(p, to, (const void *)pop(), length);
}

/* COPY-FROM-PROCESS ( from to length process -- ) */
WORD(w_copy_from_process)
{
    struct process *p = checked(pop());
    cell length = pop();
    void *to = (void *)pop();

    copy_in(p, (const void *)pop(), to, length);
}

/* PROCESS-PAGES ( n process -- address | 0 ) */
WORD(w_process_pages)
{
    struct process *p = checked(pop());

    push((cell)space_pages(p->space, pop(), SPACE_GIVEN));
}

/* FREE-PROCESS-PAGES ( address n process -- ) */
WORD(w_free_process_pages)
{
    struct process *p = checked(pop());
    ucell count = pop();

    if (!space_free_pages(p->space, pop(), count))
        fail("those pages are not allocated");
}
