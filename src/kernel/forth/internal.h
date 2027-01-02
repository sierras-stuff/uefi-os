/* What the C files of the Forth system share. The rest of the kernel only needs
 * forth.h. */
#ifndef FORTH_INTERNAL_H
#define FORTH_INTERNAL_H

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#include "boot/boot.h"
#include "cpu/cpu.h"

typedef int64_t cell;
typedef uint64_t ucell;

enum {
    IMMEDIATE = 1,              /* Runs even while compiling. */
    COMPILE_ONLY = 2,           /* Makes no sense outside a definition. */
    HIDDEN = 4,                 /* Still being defined. */
    IS_CODE = 8,                /* Other machine code can call it. */
    /* forget.fs has 16 and 32, for words that are forgotten. */
    HAS_OPERAND = 64,           /* In a definition, a number or an address follows. */
    FIRST_ONLY = 128,           /* Other processors cannot run it. */
};

struct word {
    struct word *previous;
    const void *code;
    union {
        cell *does;             /* The definition after DOES>, if any */
        cell code_length;       /* Of machine code, or of a definition */
        void (*function)(void); /* For a word in C */
    };
    const char *name;
    uint32_t length;
    uint32_t flags;
    cell body[];
};

/* A list of words, with memory of its own for what they contain. The lists form a
 * tree, because the name of each is a word in another one. A task finds the words of those that
 * are in its search order (see wordlists.c).
 *
 * A branch can be forgotten. Its lists then leave the tree and become siblings
 * of the outermost one, with only those words that are still in use. */
struct wordlist {
    struct word *latest;
    uint8_t *here, *end;
    uint8_t *code_here, *code_end;  /* in the area for machine code */
    uint8_t *start;
    struct wordlist *parent, *first_child, *next_sibling;
    struct word *name;          /* The word that enters it */
    uint64_t freed[4];          /* A bit for each page that is freed now */
    struct task *writer;        /* The last to add to it (see claim_wordlist) */
    uint8_t *system_end;        /* What comes after this is from the user. */
};

/* The words in words/ use some of these, and first.fs and wordlists.fs have them again. */
_Static_assert(offsetof(struct wordlist, latest) == 0, "layout");
_Static_assert(offsetof(struct wordlist, here) == 8, "layout");
_Static_assert(offsetof(struct wordlist, end) == 16, "layout");
_Static_assert(offsetof(struct wordlist, code_here) == 24, "layout");
_Static_assert(offsetof(struct wordlist, start) == 40, "layout");
_Static_assert(offsetof(struct wordlist, parent) == 48, "layout");
_Static_assert(offsetof(struct wordlist, first_child) == 56, "layout");
_Static_assert(offsetof(struct wordlist, next_sibling) == 64, "layout");
_Static_assert(offsetof(struct wordlist, name) == 72, "layout");
_Static_assert(offsetof(struct wordlist, freed) == 80, "layout");
_Static_assert(sizeof(struct wordlist) == 128, "layout");
_Static_assert(offsetof(struct word, code) == 8, "layout");
_Static_assert(offsetof(struct word, does) == 16, "layout");
_Static_assert(offsetof(struct word, name) == 24, "layout");
_Static_assert(offsetof(struct word, length) == 32, "layout");
_Static_assert(offsetof(struct word, flags) == 36, "layout");
_Static_assert(offsetof(struct word, body) == 40, "layout");
/* functions.fs has these numbers. */
_Static_assert(offsetof(struct framebuffer, width) == 8, "layout");
_Static_assert(offsetof(struct framebuffer, height) == 12, "layout");
_Static_assert(offsetof(struct framebuffer, stride) == 16, "layout");
_Static_assert(offsetof(struct framebuffer, scale) == 24, "layout");

/* Defines a word that is written in C. It uses push() and pop(). words/ lists
 * these words. */
#define WORD(id) void id(void); void id(void)

/* ---- words/ */

void execute(struct word *w);
bool same_text(const char *a, cell length_a, const char *b, cell length_b);
extern const uint8_t run_definition[], run_constant[], run_created[],
                     run_user[], run_wordlist[];
extern struct word word_exit, word_literal_run, word_string_run, word_w_report, word_w_code_pages, word_w_more_pages, word_w_put_code,
                   word_leave_process, word_w_go_on, word_locals_run, word_exit_locals,
                   word_local_run, word_catch, word_alone, word_undisturbed;
extern struct word *const last_built_in;

/* ---- The state of the interpreter, and forth.c */

/* The text being interpreted */
struct source_text {
    const char *text;
    cell length, position;
};

/* Wordlists, in the order in which names are looked for */
struct search_order {
    struct wordlist **lists;
    cell count, room;
};
enum { FEW_LISTS = 32 };        /* More than these are in pages. */

enum { NUMBER_ROOM = 2 * 65 };  /* Two numbers in base 2, with a sign */

/* Everything that belongs to one thread of work. What is not in here, such as the
 * dictionary, the program and the screen, is shared.
 *
 * Both stacks grow down, between unmapped pages. Running off either end causes
 * a page fault, so that no word needs to check. */
struct task {
    cell *sp, *rp;              /* words/ has these three in registers */
    cell **ip;                  /* The next cell in a definition */
    cell *stack_base;
    struct source_text source;
    cell base;
    cell compiling;             /* STATE */
    struct wordlist *current_list;  /* New words go here. It is searched first. */
    const char *error_place;    /* Where in the source the last error was. */
    ucell definition_changes;   /* Counts what it changed in the dictionary. */
    cell alone;                 /* Above 0, no other task gets a turn. */
    cell leaves;                /* A variable of DO and LEAVE (see core.fs) */
    cell loading;               /* Whether a file is running (see programs.fs) */
    cell undisturbed;           /* Above 0, Ctrl-C has to wait, too. */
    struct task *next;          /* They form a ring. */
    struct word *word;          /* What it was started with */
    cell *return_base;
    struct catcher *catcher;    /* The innermost CATCH (see errors.c) */
    uint64_t *kernel_sp;        /* While it is not running */
    uint8_t *stack_guard, *stack_top;   /* The kernel stack */
    cell defining;              /* Whether it is between : and ; */
    struct locals *locals;      /* The names of its values, or NULL */
    char number[NUMBER_ROOM];   /* For numbers.fs */
    struct processor *volatile away;    /* The other processor that has it, or NULL (see task.c) */

    /* Forth does not use what follows. */
    struct search_order order;  /* CURRENT_LIST is always the first. */
    struct wordlist *few_lists[FEW_LISTS];      /* ORDER begins with this memory. */
    cell *stack_limit, *return_limit;
    struct word *assembler;     /* If set, reads the source instead of INTERPRET. */
    bool waiting;               /* It only looks whether it can go on. */
    bool failed;                /* FAULT has happened on another processor. */
    struct fault fault;

    /* What to go back to if a definition fails */
    struct word *latest_before;
    uint8_t *here_before;
    cell *sp_before;
};
extern struct task *task;       /* The one that is running */
struct task *current_task(void);        /* also on other processors, where that is another one (processors.c) */
extern struct task main_task;   /* The one that runs what the user enters */

/* The task that gets typed keys. If another one draws an interface, it gets them
 * first, and passes on those that are not for itself. */
extern struct task *key_task;
extern struct task *ui_task;    /* or NULL */

/* The words in words/ use some of these, and first.fs and tasks.fs have them again. */
_Static_assert(offsetof(struct task, sp) == 0, "layout");
_Static_assert(offsetof(struct task, rp) == 8, "layout");
_Static_assert(offsetof(struct task, ip) == 16, "layout");
_Static_assert(offsetof(struct task, stack_base) == 24, "layout");
_Static_assert(offsetof(struct task, source) == 32, "layout");
_Static_assert(offsetof(struct task, base) == 56, "layout");
_Static_assert(offsetof(struct task, compiling) == 64, "layout");
_Static_assert(offsetof(struct task, current_list) == 72, "layout");
_Static_assert(offsetof(struct task, error_place) == 80, "layout");
_Static_assert(offsetof(struct task, definition_changes) == 88, "layout");
_Static_assert(offsetof(struct task, alone) == 96, "layout");
_Static_assert(offsetof(struct task, leaves) == 104, "layout");
_Static_assert(offsetof(struct task, loading) == 112, "layout");
_Static_assert(offsetof(struct task, undisturbed) == 120, "layout");
_Static_assert(offsetof(struct task, next) == 128, "layout");
_Static_assert(offsetof(struct task, word) == 136, "layout");
_Static_assert(offsetof(struct task, return_base) == 144, "layout");
_Static_assert(offsetof(struct task, catcher) == 152, "layout");
_Static_assert(offsetof(struct task, kernel_sp) == 160, "layout");
_Static_assert(offsetof(struct task, stack_guard) == 168, "layout");
_Static_assert(offsetof(struct task, stack_top) == 176, "layout");
_Static_assert(offsetof(struct task, defining) == 184, "layout");
_Static_assert(offsetof(struct task, locals) == 192, "layout");
_Static_assert(offsetof(struct task, number) == 200, "layout");
_Static_assert(offsetof(struct task, away) == 336, "layout");
_Static_assert(offsetof(struct task, order) == 344, "layout");

/* The accesses are volatile so that each one really happens, and can fault,
 * before the stack pointer is used again. */
static inline void push(cell value)
{
    *(volatile cell *)--task->sp = value;
}

static inline cell pop(void)
{
    return *(volatile cell *)task->sp++;
}

/* Whether to run the graphical desktop. If not, there is a text prompt. */
extern cell in_desktop;

/* Whether drawing goes to a canvas instead of the screen (see common/graphics/drawing.fs) */
extern cell canvas_in_use;
extern const struct framebuffer *display;

/* The length of the program, which is in program.fs. An error takes back what is after
 * the end of the last definition. */
extern cell program_length, program_finished;

/* Allocates pages that Forth cannot do without. */
void *require_pages(cell count);

/* Goes back to plain text output on the screen. */
void leave_graphics(void);

/* Goes on after an error that nothing caught. */
_Noreturn void restart(void);

/* ---- errors.c */

/* Returns to the innermost CATCH. If there is none, the first task goes back to
 * the prompt, and any other one ends. */
_Noreturn void throw(cell code);

/* These report an error, and throw. */
_Noreturn void fail(const char *message);
_Noreturn void fail_name(const char *name, cell length, const char *message);

/* The words CATCH and THROW */
void catch(void);
void w_throw(void);

/* Stops this task if Ctrl-C was typed for it, unless that has to wait. */
void check_interrupted(void);

/* Takes a list out of the search order that each CATCH would go back to. */
void drop_from_catchers(const struct wordlist *list);

/* Reports a CPU exception as an error. */
_Noreturn void on_fault(const struct fault *fault);

/* ---- dictionary.c */

void allot(cell size);
void align_here(void);
void comma(cell value);
struct word *create(const char *name, cell length, const void *code);
void create_parsed(const void *code);
struct word *find(const char *name, cell length);

/* Finds a word of the system that is not in the search order, as after ONLY. */
struct word *find_anywhere(const char *name, cell length);

/* Reads a name and starts a word, which stays hidden until end_definition(). */
void begin_definition(const void *code);
void end_definition(cell length);
void forget_unfinished_definition(struct task *t);
void check_not_defining(void);

/* Waits until no other task is in a definition of machine code. */
void wait_for_code(void);

/* ---- locals.c */

/* Returns where a named value of this definition is, or 0 if there is none. */
cell find_local(const char *name, cell length);
void compile_word(struct word *w);

/* ---- code.c */

void code_init(void);
enum { CODE_AREA_PAGES = 256 };             /* CODE-AREA-SIZE in functions.fs */
/* Memory for more entries of a table. common/language/tables.fs makes these blocks, and knows this, too. */
struct table_block {
    struct table_block *next;
    uint64_t pages;
    struct word *table;
    uint64_t in_kernel;         /* Processes get no copy. */
};
extern struct table_block *table_blocks;        /* of all tables */

extern uint8_t *code_area;                  /* All machine code of the user is here. */

/* Gives back the pages for machine code that have no word of the list. */
void free_code_pages(struct wordlist *list);

/* What run_c does on another processor. Of the words in C, only ERROR and THROW work there. Returns NULL if
 * this is the first processor now, where the word can go on as usual. */
cell *throw_elsewhere(struct word *w, cell *sp);

/* ---- wordlists.c */

extern struct wordlist root_list, forth_list;   /* ONLY and FORTH */

void wordlists_init(void);

/* Puts a list first in the search order of this task. The outermost one replaces all others. */
void enter_wordlist(struct wordlist *list);
void end_wordlist(void);
struct wordlist *nth_available(cell n);         /* From 0. NULL after the last. */
struct wordlist *available_to(const struct task *t, cell n);    /* The same for any task */

/* False if there is not enough memory */
bool copy_order(struct search_order *to, const struct search_order *from);
void free_order(struct search_order *order);
/* Gives the task an order that it had before. */
void restore_order(const struct search_order *order);

/* An error at the prompt takes back what the line did to the search order. */
void remember_line_order(void);
void restore_line_order(void);

/* Takes a list that is forgotten out of all search orders. It must not be the current one of
 * a task. */
void drop_from_order(struct search_order *order, const struct wordlist *list);
void drop_wordlist(const struct wordlist *list);

/* Call before adding to a list. Only one task at a time can do that. */
void claim_wordlist(struct wordlist *list);

/* Notes which words belong to the system, and tells whether an address is in another word. */
void note_system_words(void);
bool is_from_user(const void *address);

/* Goes through the whole tree, parents first, and then the forgotten lists that
 * are still in use. NULL stands for the start and the end. */
struct wordlist *next_wordlist(const struct wordlist *list);

/* ---- task.c */

void tasks_init(void);
_Noreturn void end_task(void);  /* Ends the one that is running. */

/* Called by processors.c: the first when a task goes on after go_home(), and the second on the other
 * processor, if a task has caused an exception there. */
void task_came_home(void);
void task_fails(struct task *t, uint64_t vector, uint64_t address);

/* Lets others run while this task waits for something. Returns after a moment,
 * so call it until that has happened. */
void wait_turn(void);

/* execute() looks at this between words, and then calls attend(). */
extern volatile bool attention;
void attend(void);

/* Set if the turn of the running task was over during ALONE. The others get theirs
 * right after that. If it waited for the next millisecond instead, a task that
 * uses ALONE most of the time might never let them run. */
extern bool turn_owed;

/* Set when Ctrl-C is typed (see kernel/drivers/input.fs). The code that acts on it clears it. */
extern volatile bool input_interrupted;

/* While this is not 0, Ctrl-C is a character like others, so that the editor can
 * copy with it. It still interrupts if no task reads it. */
extern volatile cell input_takes_control_c;

/* The word that runs when a device interrupts. It takes the number of the IRQ. It is in
 * kernel/drivers/interrupts.fs. */
extern struct word *interrupt_word;

/* Makes that word run for an IRQ, from 0 to 13. Returns the vector that the interrupt
 * controller has to send. */
cell connect_interrupt(cell irq);
bool in_interrupt(void);

/* Set while the running task has to stop because of Ctrl-C */
extern volatile bool stop_running;

/* ---- process.c */

/* False in the kernel, and true in the copy of this that each process has */
extern bool user_mode;

/* Ends what a process does for the kernel. 0 means that all went well. */
_Noreturn void leave_process(cell code);

/* ---- text.c */

/* Returns the text up to a delimiter, and moves past the delimiter. */
const char *parse(char delimiter, cell *length);

/* Returns the next word of the text. The length is 0 at the end. */
const char *parse_name(cell *length);
struct word *parse_word(void);
bool parse_number(const char *s, cell length, cell *value);
void print(const char *text, cell length);

#endif
