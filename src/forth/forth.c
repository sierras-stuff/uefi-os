/* The Forth system: an indirect threaded interpreter.
 *
 * Every word has a struct word, whose `code` is the address of machine code that
 * carries it out. The body of a word defined in Forth is a list of pointers to
 * other words, which execute() steps through. The address of a struct word is
 * what Forth calls an execution token.
 *
 * words.asm has execute() and nearly all of the built-in words. The parts that
 * they share are in C, with the few words that consist mostly of these:
 * dictionary.c, text.c, errors.c, and here the outer interpreter, which reads
 * the source text. The rest of the language is in core.fs. */
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "display/graphics.h"
#include "forth/forth.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum { STACK_PAGES = 4, PROGRAM_PAGES = 256, LINE_SIZE = 256 };

/* core.asm */
extern const char core_start[], core_end[];

const struct framebuffer *display;  /* for words.asm */

cell *stack_base, *stack_limit, *return_base, *return_limit;
cell *sp, *rp;
cell **ip;

cell in_desktop;

char *program;
cell program_length, program_finished;
bool line_is_in_program;            /* LOAD has already added it. */

/* ---- Outer interpreter */

static void interpret(void)
{
    cell length;

    for (;;) {
        if (assembler) {
            execute(assembler);
            if (assembler)      /* It has read everything. */
                return;
        }

        const char *name = parse_name(&length);
        if (!length)
            return;

        cell number;
        struct word *w = find(name, length);
        if (w) {
            if (compiling && !(w->flags & IMMEDIATE))
                comma((cell)w);
            else if (!compiling && (w->flags & COMPILE_ONLY))
                fail_name(name, length, "only works inside a definition");
            else
                execute(w);
        } else if (parse_number(name, length, &number)) {
            if (compiling) {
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
    struct source_text before = source_save();

    *--rp = (cell)source;       /* So that FORGET keeps the text. */
    source_restore((struct source_text){ text, length, 0 });
    interpret();
    rp++;
    source_restore(before);
}

WORD(w_evaluate) { cell length = pop(); evaluate((char *)pop(), length); }

void add_to_program(const char *text, cell length)
{
    /* As an unsigned number, a negative length is too long as well. */
    if ((ucell)length > PROGRAM_PAGES * PAGE_SIZE - program_length)
        fail("the program is too long to be saved");
    memmove(program + program_length, text, length);
    program_length += length;
}

/* Runs a line from a prompt, and adds it to the program if it belongs there. */
static void interpret_line(const char *line, cell length)
{
    ucell changes_before = definition_changes;
    bool was_compiling = compiling;

    line_is_in_program = false;
    evaluate(line, length);

    if (!line_is_in_program && (was_compiling || compiling ||
                                definition_changes != changes_before)) {
        add_to_program(line, length);
        add_to_program("\n", 1);
    }
    if (!compiling)
        program_finished = program_length;
    /* The line may itself have been run by one that did not define anything. */
    definition_changes = changes_before;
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

        line_wordlist = current_list;
        interpret_line(line, length);
        kprintf(compiling ? " compiled\n" : " ok\n");
    }
}

#define RUN(command) evaluate(command, sizeof(command) - 1)

/* Goes on after an error that nothing caught. */
_Noreturn void restart(void)
{
    sp = stack_base;
    rp = return_base;
    ip = NULL;
    if (line_wordlist)          /* The program does not have the failed line. */
        current_list = line_wordlist;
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

static cell *new_stack(void)
{
    uint8_t *pages = require_pages(STACK_PAGES + 2);

    unmap_page(pages);
    unmap_page(pages + (STACK_PAGES + 1) * PAGE_SIZE);
    return (cell *)(pages + PAGE_SIZE);
}

void forth_start(const struct boot_info *info)
{
    display = &info->fb;

    stack_limit = new_stack();
    stack_base = stack_limit + STACK_PAGES * PAGE_SIZE / sizeof(cell);
    return_limit = new_stack();
    return_base = return_limit + STACK_PAGES * PAGE_SIZE / sizeof(cell);
    sp = stack_base;
    rp = return_base;

    dictionary_init();

    program = require_pages(PROGRAM_PAGES);

    cpu_set_fault_handler(on_fault);
    evaluate(core_start, core_end - core_start);
    kprintf("\nForth is ready. Type words for a list of commands.\n");
    RUN("run-startup");
    RUN("start-desktop");       /* Returns if there is no screen. */
    leave_graphics();
    prompt();
}
