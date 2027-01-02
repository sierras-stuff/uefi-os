/* Errors: reporting them, and CATCH and THROW. */
#include <stddef.h>
#include <string.h>

#include "cpu/cpu.h"
#include "cpu/processors.h"
#include "display/console.h"
#include "forth/internal.h"
#include "memory/memory.h"

/* A CATCH that is waiting for an error, and what to restore if one comes. words/errors.asm puts this on the
 * return stack. */
struct catcher {
    struct word *word;          /* The interpreter goes on here, */
    struct word *end;           /* and then with (CATCH-ENDS). */
    struct catcher *previous;
    uint64_t *kernel_sp;
    cell *rp, *sp;
    cell **ip;
    cell *locals;               /* r15 */
    struct source_text source;
    ucell definition_changes;
    cell alone, undisturbed;
    cell list_count;
    struct wordlist *lists[];   /* the search order */
};
_Static_assert(offsetof(struct catcher, previous) == 16, "layout");
_Static_assert(offsetof(struct catcher, kernel_sp) == 24, "layout");
_Static_assert(offsetof(struct catcher, rp) == 32, "layout");
_Static_assert(offsetof(struct catcher, sp) == 40, "layout");
_Static_assert(offsetof(struct catcher, ip) == 48, "layout");
_Static_assert(offsetof(struct catcher, locals) == 56, "layout");
_Static_assert(offsetof(struct catcher, lists) == 120, "layout");

/* words/errors.asm */
_Noreturn void go_on_after(const struct catcher *catcher);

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

/* CATCH returns the code. Only memory is sure to have survived. After a stack overflow there may be no room
 * for a call, so this is done on the stack of whoever throws. The CATCH takes itself off the list first, so another
 * fault reaches the next one instead of repeating here. */
static _Noreturn void return_from_catch(cell code)
{
    struct catcher *c = task->catcher;
    struct search_order order = { .lists = c->lists, .count = c->list_count };

    task->catcher = c->previous;
    task->definition_changes = c->definition_changes;
    task->alone = c->alone;
    task->undisturbed = c->undisturbed;
    if (!task->alone && turn_owed)
        attention = true;
    task->source = c->source;
    restore_order(&order);
    task->sp = c->sp;
    push(code);
    go_on_after(c);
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
    return_from_catch(code);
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
        for (struct catcher *c = t->catcher; c; c = c->previous) {
            struct search_order order = { .lists = c->lists, .count = c->list_count };

            drop_from_order(&order, list);
            c->list_count = order.count;
        }
    } while ((t = t->next) != task);
}

/* CATCH ( xt -- 0 | code ) for C */
void catch(void)
{
    execute(&word_catch);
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
