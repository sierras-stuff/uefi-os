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
    IN_USE = 16,                /* These two are only for forget.c. */
    SEARCHED = 32,
    SIZE_SHIFT = 8,             /* Above: the size of a forgotten word, with its
                                 * name and data. */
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
 * tree. A name is looked for in the current list, then in its parent, and so on,
 * so words in other branches are out of the way.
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
    uint64_t freed[4];          /* A bit for each page that is not ours now */
    struct task *writer;        /* The last to add to it, see claim_wordlist */
};

/* The words in words/ use these. */
_Static_assert(offsetof(struct wordlist, latest) == 0, "layout");
_Static_assert(offsetof(struct wordlist, here) == 8, "layout");
_Static_assert(offsetof(struct wordlist, end) == 16, "layout");
_Static_assert(offsetof(struct wordlist, code_here) == 24, "layout");
_Static_assert(offsetof(struct word, code) == 8, "layout");
_Static_assert(offsetof(struct word, does) == 16, "layout");
_Static_assert(offsetof(struct word, flags) == 36, "layout");
_Static_assert(offsetof(struct word, body) == 40, "layout");
_Static_assert(offsetof(struct framebuffer, width) == 8, "layout");
_Static_assert(offsetof(struct framebuffer, height) == 12, "layout");
_Static_assert(offsetof(struct framebuffer, stride) == 16, "layout");

/* Defines a word that is written in C. It uses push() and pop(). words/ lists
 * these words. */
#define WORD(id) void id(void); void id(void)

/* ---- words/ */

void execute(struct word *w);
bool same_text(const char *a, cell length_a, const char *b, cell length_b);
extern const uint8_t run_definition[], run_constant[], run_created[],
                     run_user[], run_wordlist[];
extern struct word word_exit, word_literal_run, word_string_run;
extern struct word *const last_built_in;

/* ---- The state of the interpreter, and forth.c */

/* The text being interpreted */
struct source_text {
    const char *text;
    cell length, position;
};

enum { NUMBER_SIZE = 65 };      /* 64 digits in base 2, and a sign */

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
    struct wordlist *current_list;  /* New words go here. */
    const char *error_place;    /* Where in the source the last error was. */
    ucell definition_changes;   /* Counts what it changed in the dictionary. */
    cell alone;                 /* Above 0, no other task gets a turn. */
    cell leaves;                /* A variable of DO and LEAVE, see core.fs */
    cell loading;               /* Whether a file is running, see programs.fs */

    cell *stack_limit, *return_base, *return_limit;
    struct catcher *catcher;    /* The innermost CATCH, see errors.c */
    struct wordlist *line_wordlist; /* The current one before this line */
    struct word *assembler;     /* If set, reads the source instead of us. */

    /* Between : and ; and what to go back to if the definition fails */
    bool defining;
    struct word *latest_before;
    uint8_t *here_before;
    cell *sp_before;

    char number[NUMBER_SIZE];   /* The result of N>TEXT */

    struct word *word;          /* What it was started with */
    bool waiting;               /* It only looks whether it can go on. */
    uint8_t *stack_guard, *stack_top;   /* The kernel stack */
    uint64_t *kernel_sp;        /* While it is not running */
    struct task *next;          /* They form a ring. */
};
extern struct task *task;       /* The one that is running */
extern struct task main_task;   /* The one that runs what the user enters */

/* The task that gets typed keys. If another one draws an interface, it gets them
 * first, and passes on those that are not for itself. */
extern struct task *key_task;
extern struct task *ui_task;    /* or NULL */

/* The words in words/ use these. */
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

/* The program: every line entered at a prompt that defined something. Lines of
 * a definition count only once it is finished. */
extern char *program;
extern cell program_length, program_finished;
void add_to_program(const char *text, cell length);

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
void check_interrupted(void);       /* Only if Ctrl-C was typed for this task. */

/* Makes every CATCH that would go back to one list go back to another. */
void catch_replace_wordlist(const struct wordlist *old, struct wordlist *new);

/* Reports a CPU exception as an error. */
_Noreturn void on_fault(const struct fault *fault);

/* ---- dictionary.c */

void allot(cell size);
void align_here(void);
void comma(cell value);
struct word *create(const char *name, cell length, const void *code);
void create_parsed(const void *code);
struct word *find(const char *name, cell length);
struct word *find_in(const struct wordlist *list, const char *name, cell length);

/* Reads a name and starts a word, which stays hidden until end_definition(). */
void begin_definition(const void *code);
void end_definition(cell length);
void forget_unfinished_definition(struct task *t);
void check_not_defining(void);

/* Waits until no other task is in a definition, or in one of machine code. */
void wait_for_definitions(bool only_code);

/* ---- code.c */

void code_init(void);
bool is_code_address(uint64_t address);     /* in the area for machine code */

/* Gives back the blocks for machine code that have no word of the list. */
void free_code_blocks(const struct wordlist *list);

/* For after an error: if it happened while code was copied, no code could run. */
void close_code_area(void);

/* ---- wordlists.c */

extern struct wordlist root_list;
enum { WORDLIST_PAGES = 256 };      /* Memory for each other list */

void wordlists_init(void);
void enter_wordlist(struct wordlist *list);

/* Call before adding to a list. Only one task at a time can do that. */
void claim_wordlist(struct wordlist *list);
bool is_inside(const struct wordlist *list, const struct wordlist *branch);
void unlink_word(const struct word *w);

/* Goes through the whole tree, parents first, and then the forgotten lists that
 * are still in use. NULL stands for the start and the end. */
struct wordlist *next_wordlist(const struct wordlist *list);
bool word_exists(const struct word *w);

/* ---- task.c */

void tasks_init(void);
_Noreturn void end_task(void);  /* Ends the one that is running. */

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

/* Set while the running task has to stop because of Ctrl-C */
extern volatile bool stop_running;

/* ---- forget.c */

/* Frees the forgotten words that nothing uses any more. */
void free_forgotten(void);

/* ---- text.c */

/* Returns the text up to a delimiter, and moves past the delimiter. */
const char *parse(char delimiter, cell *length);

/* Returns the next word of the text. The length is 0 at the end. */
const char *parse_name(cell *length);
struct word *parse_word(void);
bool parse_number(const char *s, cell length, cell *value);
void print(const char *text, cell length);
void print_number(ucell value, bool negative, cell width);

/* ---- keys.c */

bool key_available(void);
cell read_line(char *line, cell size);

#endif
