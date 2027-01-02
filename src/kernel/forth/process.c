/* Processes: Forth in user mode, where the CPU keeps it from disturbing the kernel.
 *
 * A process has a copy of the whole dictionary and of the kernel's variables, at the same
 * addresses, so words work there as they are. Whatever it changes is its own copy. Only
 * the kernel can reach the rest: the screen, files, keys. A process calls it for that with
 * the words that processes.fs lists.
 *
 * It is not a task. A task of the kernel runs a word in it, and can wait until that is done. Or it
 * only starts the word. schedule.fs then divides the processors between all that have been
 * started. While a process runs on another processor, only its frame and its state may change
 * there. Everything else about it happens on the first one, when it has stopped for that. */
#include <string.h>

#include "cpu/cpu.h"
#include "cpu/processors.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum { STACK_PAGES = 4, MOST_ARGUMENTS = 16, SPARE_PAGES = 4 };
enum { THROW_INTERRUPTED = -28 };       /* errors.c */

/* The order of its stacks */
enum { DATA_STACK, RETURN_STACK, MACHINE_STACK, STACK_COUNT };

/* schedule.fs has these, too. */
enum process_state {
    PROCESS_FREE,               /* It has nothing to do. */
    PROCESS_READY,              /* It could go on. */
    PROCESS_RUNNING,            /* A processor has it. */
    PROCESS_STOPPED,            /* The first processor has to look at why. */
    PROCESS_HELD,               /* It is doing that, or a task waits for the process. */
    PROCESS_WAITING,            /* It has called a service that has to be tried again. */
};

struct process {
    struct interrupt_frame frame;
    uint8_t *mail;              /* A page that processes.fs puts texts on */
    struct word *signal_word;   /* What it runs for a signal, or NULL */
    cell ready;                 /* for stop.fs */
    struct process *next;       /* in the list of all */
    volatile cell state;
    cell finished;              /* FINISH-PROCESS can get the results. */
    /* Only for schedule.fs: since when it is in this state, and which processor had it last */
    cell since, processor;
    /* Only for Forth: whether START-IN-PROCESS has started the word, whether the last service has to
     * be tried again, and the server that it is, or 0 (servers.fs) */
    cell started, not_yet, server;
    cell number;                /* Never used again, unlike the address */
    cell rights;                /* Only for Forth: what the process may ask for */
    struct process *owner;      /* The process that this helps, whose space it uses, or NULL */
    struct processor *helper;   /* Then the memory of the helper, which the owner can change */
    cell quiet;                 /* Only for Forth: whether it waits for nothing but a message or a time */
    struct process *command;    /* Only for Forth: runs a command of an application for it, or NULL */
    cell program;               /* Only for Forth: the application whose file it loads, or 0 */
    volatile uint64_t used;     /* The time that processors have spent on it, in cycles, */
    volatile uint64_t began;    /* and when the one that has it now began, or 0 */
    /* Only for Forth, about messages (messages.fs): those to this server that nobody has read, from the oldest to the newest,
     * the one that it works on, and the last one that it has answered */
    cell first_message, last_message, taken, answered;
    cell asked, waits;          /* The message for its own questions, and the same while it waits for the answer */
    cell old_memory;            /* Whether it has shared memory that nobody else needs any more (sharing.fs) */
    cell numbers[5];            /* of a service that another processor does (direct.fs) */
    struct port_range *ports;   /* in PORT_PAGES pages, or NULL */
    uint64_t port_count, port_pages;
    uint64_t *space;
    uint8_t *stacks[STACK_COUNT];
    bool recovering;            /* It has not reported its last exception yet. */
    struct user_exit exit;      /* Why it has stopped */
    cell code;                  /* What a word that was only started has thrown, or 0 */
    ucell out;                  /* How many numbers that word returns */
    cell results[MOST_ARGUMENTS];
};

/* processes.fs uses these. */
_Static_assert(offsetof(struct process, frame.rbp) == 64, "layout");
_Static_assert(offsetof(struct process, mail) == 176, "layout");
_Static_assert(offsetof(struct process, signal_word) == 184, "layout");
_Static_assert(offsetof(struct process, ready) == 192, "layout");
_Static_assert(offsetof(struct process, next) == 200, "layout");
_Static_assert(offsetof(struct process, processor) == 232, "layout");
_Static_assert(offsetof(struct process, server) == 256, "layout");
_Static_assert(offsetof(struct process, number) == 264, "layout");
_Static_assert(offsetof(struct process, rights) == 272, "layout");
_Static_assert(offsetof(struct process, owner) == 280, "layout");
_Static_assert(offsetof(struct process, helper) == 288, "layout");
_Static_assert(offsetof(struct process, quiet) == 296, "layout");
_Static_assert(offsetof(struct process, command) == 304, "layout");
_Static_assert(offsetof(struct process, used) == 320, "layout");
_Static_assert(offsetof(struct process, frame.rdi) == 72, "layout");
_Static_assert(offsetof(struct process, first_message) == 336, "layout");
_Static_assert(offsetof(struct process, numbers) == 392, "layout");

bool user_mode;

/* The word that carries out calls, or 0. It gets the process and the word called. */
struct word *call_handler;

/* From the oldest to the newest */
struct process *first_process;

/* The cycles of all processes that have ended, for usage.fs */
uint64_t used_before;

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

struct table_block *table_blocks;

static bool copy_dictionary(struct process *p)
{
    for (const struct table_block *b = table_blocks; b; b = b->next)
        if (!b->in_kernel && !space_copy_pages(p->space, b, b->pages))
            return false;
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

/* Gives the first task of the process the search order of this one. */
static bool copy_order_to(struct process *p, struct task *first)
{
    const struct search_order *order = &task->order;
    uint64_t size = order->count * sizeof(*order->lists);

    first->order = (struct search_order){ main_task.few_lists, order->count, FEW_LISTS };
    if (order->count <= FEW_LISTS) {
        memcpy(first->few_lists, order->lists, size);
        return true;
    }
    uint64_t pages = (size + PAGE_SIZE - 1) / PAGE_SIZE;
    first->order.lists = space_pages(p->space, pages, SPACE_OWN);
    first->order.room = pages * PAGE_SIZE / sizeof(*order->lists);
    return first->order.lists &&
           space_copy(p->space, (uint64_t)first->order.lists, order->lists, size, true);
}

/* The variables that must not be as they are in the kernel */
static bool set_variables(struct process *p)
{
    struct task first = {
        .stack_base = (cell *)stack_end(p, DATA_STACK),
        .stack_limit = (cell *)p->stacks[DATA_STACK],
        .return_base = (cell *)stack_end(p, RETURN_STACK),
        .return_limit = (cell *)p->stacks[RETURN_STACK],
        .base = 10, .current_list = task->current_list, .next = &main_task,
    };

    if (!copy_order_to(p, &first))
        return false;
    copy_out(p, &main_task, &first, sizeof(first));
    SET(p, user_mode, true);
    SET(p, task, &main_task);
    SET(p, key_task, &main_task);
    SET(p, ui_task, NULL);
    SET(p, attention, false);
    SET(p, turn_owed, false);
    SET(p, stop_running, false);
    SET(p, input_interrupted, false);
    return true;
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
    return p->mail && set_variables(p);
}

static void free_process(struct process *p)
{
    if (p->ports)
        pages_free(p->ports, p->port_pages);
    if (p->space && !p->owner)
        space_free(p->space);
    pages_free(p, 1);
}

static cell last_number;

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
    p->number = ++last_number;
    *link_to(NULL) = p;
    push((cell)p);
}

/* NEW-HELPER ( process -- helper ) makes one that uses the memory of the process, and runs its words at the
 * same time. */
WORD(w_new_helper)
{
    struct process *owner = checked(pop()), *p;

    if (owner->owner)
        fail("a helper cannot have helpers");
    p = pages_alloc(1);
    if (!p)
        fail("there is not enough memory for a helper");
    *p = (struct process){ .space = owner->space, .owner = owner, .number = ++last_number,
                           .helper = helper_new(owner->space) };
    if (!p->helper) {
        free_process(p);
        fail("there is not enough memory for a helper");
    }
    *link_to(NULL) = p;
    push((cell)p);
}

/* (END-PROCESS) ( process -- ) */
WORD(w_end_process)
{
    struct process *p = checked(pop());

    if (p->state != PROCESS_FREE)
        fail("the process is running");
    for (const struct process *h = first_process; h; h = h->next)
        if (h->owner == p)
            fail("the process has helpers");
    *link_to(p) = p->next;
    used_before += p->used;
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

/* ---- Helpers. They run words as other processors do in the kernel (processors.c), so they cannot use services,
 * tasks or CATCH. */

/* In user mode */
static _Noreturn void run_as_helper(struct processor *h)
{
    h->sp = execute_elsewhere(h->work, h->sp, h->return_top);
    h->work = NULL;
    leave_process(0);
}

/* START-HELPER ( helper -- ) makes it ready. The process has put the word and the stack in the memory of the
 * helper. */
WORD(w_start_helper)
{
    struct process *p = checked(pop());

    if (!p->helper || p->state != PROCESS_FREE)
        fail("that helper cannot start");
    p->frame = (struct interrupt_frame){
        .rip = (uint64_t)run_as_helper, .rdi = (uint64_t)p->helper,
        .rsp = helper_stack_top(p->helper) - 8,
    };
    p->started = true;
    p->state = PROCESS_READY;
}

/* Its work is done, or cannot go on. The kernel can use the memory of a helper directly, as that belongs to the
 * space until the end. Whatever the process has written there is only written and compared here. */
static void attend_helper(struct process *p, const struct user_exit *exit)
{
    bool called = exit->vector == VECTOR_CALL;

    if (called && p->frame.rdi == (uint64_t)&word_leave_process)
        return;
    processor_note_error(p->helper, exit->vector, called ? p->frame.rdi : exit->address);
    p->helper->work = NULL;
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
    catch();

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

/* Looks at why the process has stopped. Returns true if the word has ended, with what it has
 * thrown, or 0. */
static bool attend_process(struct process *p, const struct user_exit *exit, cell *code)
{
    if (exit->vector == VECTOR_CALL) {
        if (p->frame.rdi == (uint64_t)&word_leave_process) {
            *code = p->frame.rsi;
            return true;
        }
        answer_call(p);
    } else if (exit->vector < VECTOR_TIMER) {
        report_exception(p, exit);
    } else {
        check_interrupted();
    }
    return false;
}

/* Lets this processor run the process until something interrupts it, and counts the time. */
static struct user_exit run_counted(struct process *p, const void *mark, bool once)
{
    struct user_exit exit;

    p->began = cycles();
    exit = cpu_run_user_mode(&p->frame, p->space, p->ports, p->port_count, mark, once);
    p->used += cycles() - p->began;
    p->began = 0;
    return exit;
}

/* Goes on until the word has ended. It runs under CATCH, so that the process does not stay held
 * after an error in here. */
static cell run(struct process *p)
{
    struct user_exit exit;
    cell code;

    do {
        exit = run_counted(p, NULL, false);
    } while (!attend_process(p, &exit, &code));
    return code;
}

/* (RUN-PROCESS) ( process -- code ) */
WORD(w_go_on) { push(run((struct process *)pop())); }

/* Takes ( i*x in out xt process -- ) and prepares the process for running the word. IN and OUT are
 * how many numbers the word takes and returns. */
static struct process *prepare_run(ucell *returned)
{
    struct process *p = checked(pop());
    struct word *w = (struct word *)pop();
    ucell out = pop(), in = pop();
    cell numbers[MOST_ARGUMENTS];
    struct task first;

    if (in > MOST_ARGUMENTS || out > MOST_ARGUMENTS)
        fail("that is too much for a process");
    if (p->owner)
        fail("a helper only works for its process");
    if (p->state != PROCESS_FREE)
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
    *returned = out;
    return p;
}

static void copy_results(struct process *p, cell *results, ucell count)
{
    cell *sp;

    copy_in(p, &main_task.sp, &sp, sizeof(sp));
    copy_in(p, sp, results, count * sizeof(cell));
}

/* Leaves the numbers on the stack, or throws the code. */
static void return_results(const cell *results, ucell count, cell code)
{
    if (code) {
        push(code);
        w_throw();
    }
    while (count)
        push(results[--count]);
}

/* (IN-PROCESS) ( i*x in out xt process -- j*x ) runs a word in user mode, and waits for it. */
WORD(w_run_process)
{
    ucell out;
    struct process *p = prepare_run(&out);
    cell results[MOST_ARGUMENTS], failed, code;

    p->state = PROCESS_HELD;
    p->started = false;
    push((cell)p);
    push((cell)&word_w_go_on);
    catch();
    p->state = PROCESS_FREE;
    failed = pop();
    if (failed)
        throw(failed);
    code = pop();
    if (!code)
        copy_results(p, results, out);
    return_results(results, out, code);
}

/* START-IN-PROCESS ( i*x in out xt process -- ) only makes it ready. */
WORD(w_start_process)
{
    ucell out;
    struct process *p = prepare_run(&out);

    p->out = out;
    p->finished = false;
    p->started = true;
    p->state = PROCESS_READY;
}

/* (ATTEND-PROCESS) ( process -- ended? ) does what a process that was started has stopped for. If
 * the service could not do its work yet, this can be called again, as nothing has changed. */
WORD(w_attend_process)
{
    struct process *p = (struct process *)pop();
    bool ended;

    /* Nothing has happened. Ctrl-C is for the task that waits, and is no reason to end this. */
    if (p->exit.vector >= VECTOR_TIMER && p->exit.vector != VECTOR_CALL) {
        push(false);
        return;
    }
    p->code = 0;
    if (p->helper) {
        attend_helper(p, &p->exit);
        push(-true);
        return;
    }
    ended = attend_process(p, &p->exit, &p->code);

    if (ended && !p->code)
        copy_results(p, p->results, p->out);
    push(-ended);
}

/* END-RUN ( code process -- ) ends the word in a process that has stopped, whatever it was doing.
 * With a code, that is what it has thrown. */
WORD(w_end_run)
{
    struct process *p = checked(pop());
    cell code = pop();

    if (code)
        p->code = code;
    p->finished = true;
    p->waits = 0;
    p->state = PROCESS_FREE;
}

/* FINISH-PROCESS ( process -- j*x ) gets the results once it is finished, or throws its error. */
WORD(w_finish_process)
{
    struct process *p = checked(pop());

    if (!p->finished)
        fail("the process has no results");
    p->finished = false;
    return_results(p->results, p->out, p->code);
}

/* A processor that runs processes needs its tables in the page tables of each. */
void process_add_tables(struct process *p, const struct cpu_tables *tables)
{
    if (!space_has(p->space, tables))
        space_map(p->space, tables, tables, cpu_tables_pages(), SPACE_KERNEL);
}

bool process_has_tables(const struct process *p, const struct cpu_tables *tables)
{
    return space_has(p->space, tables);
}

/* Any processor can call this. It returns when something interrupts the process, with the word that the process has
 * called, or 0. That can be any number, as it comes from the process. The caller sets the state. */
cell process_run_slice(struct process *p)
{
    p->exit = run_counted(p, p->helper, true);
    return p->exit.vector == VECTOR_CALL && !p->helper ? (cell)p->frame.rdi : 0;
}

/* These copy numbers while this processor has the process. They return false for a wrong address, because an error could
 * only be reported on the first processor. */
bool process_give(struct process *p, void *to, const void *from, cell length)
{
    return space_copy(p->space, (uint64_t)to, (void *)from, length, true);
}

bool process_take(struct process *p, const void *from, void *to, cell length)
{
    return space_copy(p->space, (uint64_t)from, to, length, false);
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

/* COPY-ROWS ( from from-row to to-row bytes rows process -- flag ) copies a rectangle of a picture. The numbers
 * with ROW are the bytes from one row to the next. It returns false if the process has no such memory. */
WORD(w_copy_rows)
{
    struct process *p = checked(pop());
    cell rows = pop(), bytes = pop(), to_row = pop();
    uint8_t *to = (uint8_t *)pop();
    cell from_row = pop(), from = pop();
    bool copied = true;

    for (cell i = 0; i < rows && copied; i++)
        copied = space_copy(p->space, (uint64_t)from + (uint64_t)i * (uint64_t)from_row, to + i * to_row, bytes, false);
    push(-copied);
}

/* OWN-PAGES ( process -- n ) is how many pages would be free without the process. A helper has none of its own. */
WORD(w_own_pages)
{
    const struct process *p = checked(pop());

    push(p->owner ? 0 : (cell)space_count(p->space));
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

/* PROCESS-CODE ( n process -- address | 0 ) allocates pages for machine code of the process, which it cannot
 * change. */
WORD(w_process_code)
{
    struct process *p = checked(pop());

    push((cell)space_pages(p->space, pop(), SPACE_OWN_CODE));
}

/* WRITE-CODE ( from to length process -- ) puts code there. */
WORD(w_write_code)
{
    struct process *p = checked(pop());
    cell length = pop(), to = pop();

    if (!space_write_code(p->space, to, (const void *)pop(), length))
        fail("the process has no memory for code there");
}

/* ALLOW-PORTS ( first count process -- ) lets a process use these ports, besides those that it can use already. */
WORD(w_allow_ports)
{
    struct process *p = checked(pop());
    ucell count = pop(), first = pop();

    if (first > 0xffff || count > 0xffff || first + count > 0x10000)
        fail("there are no such ports");
    if (p->port_count == p->port_pages * (PAGE_SIZE / sizeof(*p->ports))) {
        uint64_t pages = p->port_pages ? 2 * p->port_pages : 1;
        struct port_range *more = pages_alloc(pages);

        if (!more)
            fail("there is not enough memory");
        if (p->ports) {
            memcpy(more, p->ports, p->port_count * sizeof(*more));
            pages_free(p->ports, p->port_pages);
        }
        p->ports = more;
        p->port_pages = pages;
    }
    p->ports[p->port_count++] = (struct port_range){ first, count };
}

/* ALLOW-DEVICE ( address n process -- ) lets it use pages with registers of a device. */
WORD(w_allow_device)
{
    struct process *p = checked(pop());
    ucell count = pop(), address = pop();

    if (address % PAGE_SIZE || !space_map_device(p->space, address, count, SPACE_DEVICE))
        fail("the process has other memory there");
}

/* ALLOW-SCREEN ( process -- ) lets it write to the memory of the screen, if there is a screen. */
WORD(w_allow_screen)
{
    struct process *p = checked(pop());
    uint64_t start = (uint64_t)display->pixels;
    uint64_t end = start + (uint64_t)display->stride * display->full_height * 4;
    uint64_t first = start & ~(PAGE_SIZE - 1);

    if (start && !space_map_device(p->space, first, (end - first + PAGE_SIZE - 1) / PAGE_SIZE,
                                   SPACE_SCREEN))
        fail("the process has other memory there");
}

/* (SHARE-PAGES) ( n process other -- address | 0 ) allocates pages that both can use, and the
 * kernel. OTHER can be 0. */
WORD(w_share_pages)
{
    cell address = pop();
    struct process *other = address ? checked(address) : NULL;
    struct process *p = checked(pop());

    push((cell)space_shared_pages(p->space, other ? other->space : NULL, pop()));
}

/* UNSHARE-PAGES ( address n process -- ) takes them from one process, which must not be running. */
WORD(w_unshare_pages)
{
    struct process *p = checked(pop());
    ucell count = pop();

    space_unmap(p->space, (void *)pop(), count);
}
