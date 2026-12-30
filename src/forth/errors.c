/* Errors: reporting them, and CATCH and THROW. */
#include "cpu/cpu.h"
#include "display/console.h"
#include "drivers/input.h"
#include "forth/internal.h"
#include "memory/memory.h"

/* A CATCH that is waiting for an error, and what to restore if one comes. */
struct catcher {
    struct catcher *previous;
    void *context[5];           /* for __builtin_setjmp */
    cell *sp, *rp;
    cell **ip;
    const char *source;
    cell source_length, source_position;
    ucell definition_changes;
};
static struct catcher *catcher;
static cell thrown;
const char *error_place;            /* Where in the source it happened. */

enum { THROW_ERROR = -1, THROW_INTERRUPTED = -28 };

/* Returns to the innermost CATCH, or to the prompt if there is none. */
_Noreturn void throw(cell code)
{
    forget_unfinished_definition();
    program_length = program_finished;
    input_interrupted = false;
    cpu_set_fault_handler(on_fault);

    if (!catcher)
        restart_stack(restart);
    thrown = code;
    __builtin_longjmp(catcher->context, 1);
}

/* Call before printing an error. If nothing catches it, the text has to be
 * visible at the prompt. The desktop shows it in a window. */
static void begin_error(void)
{
    error_place = source + source_position;
    if (!catcher && !in_desktop)
        leave_graphics();
    kprintf("\n");
}

_Noreturn void fail(const char *message)
{
    begin_error();
    kprintf("error: %s\n", message);
    throw(THROW_ERROR);
}

_Noreturn void fail_name(const char *name, cell length,
                                const char *message)
{
    begin_error();
    kprintf("error: ");
    print(name, length);
    kprintf(" %s\n", message);
    throw(THROW_ERROR);
}

void check_interrupted(void)
{
    if (input_interrupted) {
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

/* Runs on a separate stack after an exception, or after Ctrl-C in machine
 * code. */
_Noreturn void on_fault(const struct fault *fault)
{
    check_interrupted();
    if (fault->is_page_fault) {
        if (in_page_below(fault->address, stack_limit))
            fail("stack overflow");
        if (in_page_at(fault->address, stack_base))
            fail("stack underflow");
        if (in_page_below(fault->address, return_limit))
            fail("return stack overflow");
        if (in_page_at(fault->address, return_base))
            fail("return stack underflow");
        begin_error();
        kprintf("error: cannot access address $%lx\n", fault->address);
        throw(THROW_ERROR);
    }
    fail(fault->name);
}

WORD(w_error)
{
    cell length = pop();
    const char *message = (const char *)pop();

    begin_error();
    kprintf("error: ");
    print(message, length);
    kprintf("\n");
    throw(THROW_ERROR);
}

/* ERROR-ABOUT ( name length message length -- ) */
WORD(w_error_about)
{
    cell length = pop();
    const char *message = (const char *)pop();
    cell name_length = pop();
    const char *name = (const char *)pop();

    begin_error();
    kprintf("error: ");
    print(name, name_length);
    kprintf(" ");
    print(message, length);
    kprintf("\n");
    throw(THROW_ERROR);
}

/* CATCH ( xt -- 0 | code ) runs a word, and returns what it threw. */
WORD(w_catch)
{
    struct word *w = (struct word *)pop();
    struct catcher new = {
        .previous = catcher, .sp = sp, .rp = rp, .ip = ip, .source = source,
        .source_length = source_length, .source_position = source_position,
        .definition_changes = definition_changes,
    };

    if (__builtin_setjmp(new.context) == 0) {
        catcher = &new;
        execute(w);
        catcher = catcher->previous;
        push(0);
    } else {
        /* throw() got us here. Only memory is sure to have survived. */
        sp = catcher->sp;
        rp = catcher->rp;
        ip = catcher->ip;
        source = catcher->source;
        source_length = catcher->source_length;
        source_position = catcher->source_position;
        definition_changes = catcher->definition_changes;
        catcher = catcher->previous;
        push(thrown);
    }
}

WORD(w_throw)
{
    cell code = pop();

    if (!code)
        return;
    /* Our own codes mean that the error was reported when it happened. */
    if (!catcher && code != THROW_ERROR && code != THROW_INTERRUPTED) {
        begin_error();
        kprintf("error: nothing caught %ld\n", (long)code);
    }
    throw(code);
}
