/* The Forth system: an indirect threaded interpreter.
 *
 * Every word has a struct word, whose `code` is the address of machine code that
 * carries it out. The body of a word defined in Forth is a list of pointers to
 * other words, which execute() steps through. The address of a struct word is
 * what Forth calls an execution token.
 *
 * words/ has execute() and the simple words, in assembly. The C files have what has
 * to be there before anything in Forth can run, or while it cannot: reading and
 * defining words, errors, and switching between tasks. This one has the outer
 * interpreter, which reads the source text. The rest is in Forth: a small part
 * in the kernel, from core.fs on, which then loads all others. The loader has put them in memory. */
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "forth/forth.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

/* core.asm */
extern const char core_start[], core_end[];

const struct framebuffer *display;
const struct boot_file *boot_files; /* for boot.fs */
const uint8_t *boot_sector;         /* for drives.fs */

cell in_desktop;
cell canvas_in_use;

cell program_length, program_finished;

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

        cell number = find_local(name, length);
        if (number) {
            comma((cell)&word_local_run);
            comma(number);
            continue;
        }
        struct word *w = find(name, length);
        if (w) {
            if (task->compiling && !(w->flags & IMMEDIATE))
                compile_word(w);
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

/* ---- Startup and the prompt */

/* Goes back to plain text output on the screen. */
void leave_graphics(void)
{
    if (canvas_in_use) {
        canvas_in_use = false;
        console_capture(false);
        console_clear();
    } else {
        /* There was no desktop yet, so nothing that was printed is on the screen. */
        console_show_report();
    }
}

/* For words from files that load.fs does not have to include. The user may have made them
 * unavailable, which does not matter here. */
static void run_if_loaded(const char *name)
{
    struct word *w = find_anywhere(name, strlen(name));

    if (w)
        execute(w);
}

/* The prompt is in program.fs, on the disk. Without it, the system cannot continue after an error,
 * which has been printed. */
static _Noreturn void prompt(void)
{
    run_if_loaded("(prompt)");
    panic("forth: there is no prompt yet, as its files could not be loaded");
}

/* Goes on after an error that nothing caught. */
_Noreturn void restart(void)
{
    task->sp = task->stack_base;
    task->rp = task->return_base;
    task->ip = NULL;
    task->alone = task->undisturbed = 0;
    key_task = &main_task;
    input_takes_control_c = false;  /* until the desktop says so again */
    if (ui_task == &main_task)
        ui_task = NULL;
    /* The program does not have the failed line. The desktop catches the errors of
     * the lines in its window, so there this is already right. */
    if (!in_desktop)
        restore_line_order();
    if (in_desktop)
        run_if_loaded("run-desktop");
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
    boot_files = info->files;
    boot_sector = info->first_sector;
    tasks_init();
    code_init();
    wordlists_init();

    cpu_set_fault_handler(on_fault);
    evaluate(core_start, core_end - core_start);
    kprintf("\nForth is ready. Type help to look up words.\n");
    note_system_words();
    run_if_loaded("run-startup");
    run_if_loaded("start-desktop");     /* Returns if there is no screen. */
    leave_graphics();
    prompt();
}
