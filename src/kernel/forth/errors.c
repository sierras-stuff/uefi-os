/* Errors: reporting them, and CATCH and THROW. */
#include <string.h>

#include "cpu/cpu.h"
#include "cpu/processors.h"
#include "display/console.h"
#include "forth/internal.h"
#include "memory/memory.h"

/* A CATCH that is waiting for an error, and what to restore if one comes. */
struct catcher {
    struct catcher *previous;
    void *context[5];           /* for __builtin_setjmp */
    cell *sp, *rp;
    cell **ip;
    struct source_text source;
    struct search_order order;
    ucell definition_changes;
    cell alone, undisturbed;
};
static cell thrown;

enum { THROW_ERROR = -1, THROW_INTERRUPTED = -28 };
enum { THROW_NOT_YET = -100 };  /* A service will be tried again (processes.fs). */

/* Ctrl-C has reached its goal if the command of the first task ends. An error elsewhere does not do
 * that, nor one that is caught where Ctrl-C has to wait anyway. */
static bool answers_interrupt(cell code)
{
    if (code == THROW_INTERRUPTED)
        return true;
    return task == &main_task && code != THROW_NOT_YET &&
           !(task->catcher && task->catcher->undisturbed);
}

/* Returns to the innermost CATCH. If there is none, the first task goes back to
 * the prompt, and any other one ends. */
_Noreturn void throw(cell code)
{
    if (in_interrupt())         /* What it interrupted cannot go on. */
        panic("a word for interrupts caused an error");
    forget_unfinished_definition(task);
    if (task == &main_task)     /* Others do not add to the program. */
        program_length = program_finished;
    if (answers_interrupt(code))
        input_interrupted = stop_running = false;
    cpu_set_fault_handler(on_fault);

    if (!task->catcher) {
        if (user_mode)
            leave_process(code);
        if (task == &main_task)
            restart_stack(restart);
        kprintf("the task has ended\n");
        end_task();
    }
    thrown = code;
    __builtin_longjmp(task->catcher->context, 1);
}

/* Call before printing an error. If nothing catches it, the text has to be
 * visible at the prompt. The desktop shows it in a window. */
static void begin_error(void)
{
    task->error_place = task->source.text + task->source.position;
    if (!task->catcher && !in_desktop)
        leave_graphics();
    kprintf("\n");
}

static void print_error(const char *name, cell name_length, const char *message,
                        cell length)
{
    begin_error();
    kprintf("error: ");
    if (name_length) {
        print(name, name_length);
        kprintf(" ");
    }
    print(message, length);
    kprintf("\n");
}

/* (REPORT) ( name length message length -- ) prints an error. */
WORD(w_report)
{
    cell length = pop();
    const char *message = (const char *)pop();
    cell name_length = pop();

    print_error((const char *)pop(), name_length, message, length);
}

/* Reports "error: name message", or without a name if its length is 0. */
static _Noreturn void report(const char *name, cell name_length,
                             const char *message, cell length)
{
    if (user_mode) {
        /* The kernel has to print it, and THROW will forget what is on the stack. That
         * may be full. */
        task->error_place = task->source.text + task->source.position;
        task->sp = task->stack_base;
        push((cell)name);
        push(name_length);
        push((cell)message);
        push(length);
        execute(&word_w_report);
    } else {
        print_error(name, name_length, message, length);
    }
    throw(THROW_ERROR);
}

static cell text_length(const char *text)
{
    cell length = 0;

    while (text[length])
        length++;
    return length;
}

_Noreturn void fail(const char *message)
{
    report(NULL, 0, message, text_length(message));
}

_Noreturn void fail_name(const char *name, cell length, const char *message)
{
    report(name, length, message, text_length(message));
}

void check_interrupted(void)
{
    if (task->undisturbed)
        return;
    if (stop_running || (input_interrupted && task == &main_task)) {
        console_show_cursor(false);     /* It may have waited for a key. */
        begin_error();
        kprintf("stopped\n");
        throw(THROW_INTERRUPTED);
    }
}

static bool in_page_below(uint64_t address, const cell *limit)
{
    return address / PAGE_SIZE == (uint64_t)limit / PAGE_SIZE - 1;
}

static bool in_page_at(uint64_t address, const cell *end)
{
    return address / PAGE_SIZE == (uint64_t)end / PAGE_SIZE;
}

static _Noreturn void fail_access(uint64_t address)
{
    static const char text[] = "cannot access address $";
    char message[sizeof(text) + 16];
    cell length = sizeof(text) - 1;
    int digits = 1;

    memcpy(message, text, length);
    while (digits < 16 && address >> 4 * digits)
        digits++;
    while (digits--)
        message[length++] = "0123456789abcdef"[address >> 4 * digits & 15];
    report(NULL, 0, message, length);
}

/* Runs on a separate stack after an exception, or after Ctrl-C in machine
 * code. */
_Noreturn void on_fault(const struct fault *fault)
{
    check_interrupted();
    if (fault->is_page_fault) {
        if (in_page_below(fault->address, task->stack_limit))
            fail("stack overflow");
        if (in_page_at(fault->address, task->stack_base))
            fail("stack underflow");
        if (in_page_below(fault->address, task->return_limit))
            fail("return stack overflow");
        if (in_page_at(fault->address, task->return_base))
            fail("return stack underflow");
        fail_access(fault->address);
    }
    fail(fault->name);
}

WORD(w_error)
{
    cell length = pop();

    report(NULL, 0, (const char *)pop(), length);
}

cell *throw_elsewhere(struct word *w, cell *sp)
{
    cell n = *sp++;

    if (w->function == w_throw && !n)
        return sp;
    if (go_home())
        return NULL;
    if (w->function == w_error)
        processor_fail((const char *)*sp, n, 0);
    processor_fail("", 0, n);
}

/* ERROR-ABOUT ( name length message length -- ) */
WORD(w_error_about)
{
    cell length = pop();
    const char *message = (const char *)pop();
    cell name_length = pop();

    report((const char *)pop(), name_length, message, length);
}

/* CHECK-STOP ( -- ) */
WORD(w_check_stop) { check_interrupted(); }

void drop_from_catchers(const struct wordlist *list)
{
    struct task *t = task;

    do {
        for (struct catcher *c = t->catcher; c; c = c->previous)
            drop_from_order(&c->order, list);
    } while ((t = t->next) != task);
}

/* CATCH ( xt -- 0 | code ) runs a word, and returns what it threw. */
WORD(w_catch)
{
    struct word *w = (struct word *)pop();
    struct catcher new = {
        .previous = task->catcher,
        .sp = task->sp, .rp = task->rp, .ip = task->ip,
        .source = task->source,
        .definition_changes = task->definition_changes, .alone = task->alone,
        .undisturbed = task->undisturbed,
    };

    /* On the stack, this memory lasts as long as the catcher. */
    new.order.count = task->order.count;
    new.order.lists = __builtin_alloca(new.order.count * sizeof(*new.order.lists));
    memcpy(new.order.lists, task->order.lists, new.order.count * sizeof(*new.order.lists));
    if (__builtin_setjmp(new.context) == 0) {
        task->catcher = &new;
        execute(w);
        task->catcher = task->catcher->previous;
        push(0);
    } else {
        /* throw() continues here. Only memory is sure to have survived. After a
         * stack overflow there may be no room for a call here. This CATCH takes itself off the list
         * first, so another fault reaches the next one instead of repeating here. */
        struct catcher *self = task->catcher;
        task->catcher = self->previous;
        task->sp = self->sp;
        task->rp = self->rp;
        task->ip = self->ip;
        task->definition_changes = self->definition_changes;
        task->alone = self->alone;
        task->undisturbed = self->undisturbed;
        if (!task->alone && turn_owed)
            attention = true;
        task->source = self->source;
        restore_order(&self->order);
        push(thrown);
    }
}

WORD(w_throw)
{
    cell code = pop();

    if (!code)
        return;
    /* Codes of the system mean that the error was reported when it happened. */
    if (!task->catcher && !user_mode && code != THROW_ERROR && code != THROW_INTERRUPTED) {
        begin_error();
        kprintf("error: nothing caught %ld\n", (long)code);
    }
    throw(code);
}
