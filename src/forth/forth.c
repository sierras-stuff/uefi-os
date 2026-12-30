/* The Forth system: an indirect threaded interpreter.
 *
 * Every word has a struct word, whose `code` is the address of machine code that
 * carries it out. The body of a word defined in Forth is a list of pointers to
 * other words, which execute() steps through. The address of a struct word is
 * what Forth calls an execution token.
 *
 * words/ has execute() and nearly all of the built-in words, in assembly. The
 * parts that they share are in the C files, with the few words that consist mostly
 * of these. This one has the outer interpreter, which reads the source text. The
 * rest of the language is in core.fs. */
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "display/graphics.h"
#include "drivers/input.h"
#include "forth/forth.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum { PROGRAM_PAGES = 256, LINE_SIZE = 256 };

/* core.asm */
extern const char core_start[], core_end[];

const struct framebuffer *display;  /* for words/ */

cell in_desktop;

char *program;
cell program_length, program_finished;
bool line_is_in_program;            /* LOAD has already added it. */

/* ---- Outer interpreter */

static void interpret(void)
{
    cell length;

    for (;;) {
        if (task->assembler) {
            execute(task->assembler);
            if (task->assembler)    /* It has read everything. */
                return;
        }

        const char *name = parse_name(&length);
        if (!length)
            return;

        cell number;
        struct word *w = find(name, length);
        if (w) {
            if (task->compiling && !(w->flags & IMMEDIATE))
                comma((cell)w);
            else if (!task->compiling && (w->flags & COMPILE_ONLY))
                fail_name(name, length, "only works inside a definition");
            else
                execute(w);
        } else if (parse_number(name, length, &number)) {
            if (task->compiling) {
                comma((cell)&word_literal_run);
                comma(number);
            } else {
                push(number);
            }
        } else {
            fail_name(name, length, "is not defined");
        }
    }
}

static void evaluate(const char *text, cell length)
{
    struct source_text before = task->source;

    *--task->rp = (cell)before.text;    /* So that FORGET keeps the text. */
    task->source = (struct source_text){ text, length, 0 };
    interpret();
    task->rp++;
    task->source = before;
}

WORD(w_evaluate) { cell length = pop(); evaluate((char *)pop(), length); }

void add_to_program(const char *text, cell length)
{
    if (task != &main_task)
        return;
    /* As an unsigned number, a negative length is too long as well. */
    if ((ucell)length > PROGRAM_PAGES * PAGE_SIZE - program_length)
        fail("the program is too long to be saved");
    memmove(program + program_length, text, length);
    program_length += length;
}

/* Runs a line from a prompt, and adds it to the program if it belongs there. */
static void interpret_line(const char *line, cell length)
{
    if (task != &main_task) {   /* The program is what the user enters. */
        evaluate(line, length);
        return;
    }

    ucell changes_before = task->definition_changes;
    bool was_compiling = task->compiling;

    line_is_in_program = false;
    evaluate(line, length);

    if (!line_is_in_program && (was_compiling || task->compiling ||
                                task->definition_changes != changes_before)) {
        add_to_program(line, length);
        add_to_program("\n", 1);
    }
    if (!task->compiling)
        program_finished = program_length;
    /* The line may itself have been run by one that did not define anything. */
    task->definition_changes = changes_before;
    line_is_in_program = true;
}

WORD(w_interpret_line)
{
    cell length = pop();
    interpret_line((const char *)pop(), length);
}

/* ---- Startup and the prompt */

/* Goes back to plain text output on the screen. */
void leave_graphics(void)
{
    console_capture(false);
    if (graphics_canvas_in_use()) {
        graphics_use_canvas(false);
        console_clear();
    }
}

static _Noreturn void prompt(void)
{
    static char line[LINE_SIZE];

    for (;;) {
        cell length = read_line(line, sizeof(line));

        task->line_wordlist = task->current_list;
        interpret_line(line, length);
        kprintf(task->compiling ? " compiled\n" : " ok\n");
    }
}

#define RUN(command) evaluate(command, sizeof(command) - 1)

/* Goes on after an error that nothing caught. */
_Noreturn void restart(void)
{
    task->sp = task->stack_base;
    task->rp = task->return_base;
    task->ip = NULL;
    task->alone = 0;
    key_task = &main_task;
    input_takes_control_c = false;  /* until the desktop says so again */
    if (ui_task == &main_task)
        ui_task = NULL;
    /* The program does not have the failed line. The desktop catches the errors of
     * the lines in its window, so there this is already right. */
    if (task->line_wordlist && !in_desktop)
        task->current_list = task->line_wordlist;
    if (in_desktop && find("run-desktop", 11))
        RUN("run-desktop");
    in_desktop = false;         /* It has ended, or was forgotten. */
    leave_graphics();
    prompt();
}

void *require_pages(cell count)
{
    void *pages = pages_alloc(count);

    if (!pages)
        panic("forth: out of memory");
    return pages;
}

void forth_start(const struct boot_info *info)
{
    display = &info->fb;
    tasks_init();
    code_init();
    wordlists_init();
    program = require_pages(PROGRAM_PAGES);

    cpu_set_fault_handler(on_fault);
    evaluate(core_start, core_end - core_start);
    kprintf("\nForth is ready. Type words for a list of commands.\n");
    RUN("run-startup");
    RUN("start-desktop");       /* Returns if there is no screen. */
    leave_graphics();
    prompt();
}
