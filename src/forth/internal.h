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
};

/* words.asm uses these. */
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

/* Defines a word that is written in C. It uses push() and pop(). words.asm lists
 * these words. */
#define WORD(id) void id(void); void id(void)

/* ---- words.asm */

void execute(struct word *w);
bool same_text(const char *a, cell length_a, const char *b, cell length_b);
extern const uint8_t run_definition[], run_constant[], run_created[],
                     run_user[], run_wordlist[];
extern struct word word_exit, word_literal_run, word_string_run;
extern struct word *const last_built_in;

/* ---- forth.c: the interpreter, and its state */

/* Both stacks grow down, between unmapped pages. Running off either end causes
 * a page fault, so that no word needs to check. */
extern cell *stack_base, *stack_limit, *return_base, *return_limit;

/* NASM knows sp and ip as registers, so these have other names there. While
 * words.asm runs, it has them in registers. */
extern cell *sp __asm__("forth_sp"), *rp __asm__("forth_rp");
extern cell **ip __asm__("forth_ip");   /* The next cell in a definition */

/* The accesses are volatile so that each one really happens, and can fault,
 * before the stack pointer is used again. */
static inline void push(cell value)
{
    *(volatile cell *)--sp = value;
}

static inline cell pop(void)
{
    return *(volatile cell *)sp++;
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

extern const char *error_place;     /* Where in the source it happened. */

/* Returns to the innermost CATCH, or to the prompt if there is none. */
_Noreturn void throw(cell code);

/* These report an error, and throw. */
_Noreturn void fail(const char *message);
_Noreturn void fail_name(const char *name, cell length, const char *message);
void check_interrupted(void);       /* Only if Ctrl-C was typed. */

/* Makes every CATCH that would go back to one list go back to another. */
void catch_replace_wordlist(const struct wordlist *old, struct wordlist *new);

/* Reports a CPU exception as an error. */
_Noreturn void on_fault(const struct fault *fault);

/* ---- dictionary.c */

extern struct wordlist *current_list;   /* New words go here. */
extern struct wordlist *line_wordlist;  /* The current one before this line */
extern ucell definition_changes;    /* Counts additions to the dictionary. */
extern cell compiling;              /* STATE */
extern struct word *assembler;      /* If set, reads the source instead of us. */

void dictionary_init(void);
void allot(cell size);
void align_here(void);
void comma(cell value);
void create_parsed(const void *code);
void enter_wordlist(struct wordlist *list);

extern struct wordlist root_list;
enum { WORDLIST_PAGES = 256 };      /* Memory for each other list */

void check_not_defining(void);
bool is_inside(const struct wordlist *list, const struct wordlist *branch);
void unlink_word(const struct word *w);

bool is_code_address(uint64_t address);     /* in the area for it */

/* Gives back the blocks for machine code that have no word of the list. */
void free_code_blocks(const struct wordlist *list);

/* Goes through the whole tree, parents first, and then the forgotten lists that
 * are still in use. NULL stands for the start and the end. */
struct wordlist *next_wordlist(const struct wordlist *list);
bool word_exists(const struct word *w);
struct word *find(const char *name, cell length);
void forget_unfinished_definition(void);

/* ---- forget.c */

/* Frees the forgotten words that nothing uses any more. */
void free_forgotten(void);

/* ---- text.c */

/* The text being interpreted */
extern const char *source;
extern cell source_length, source_position;

/* For going back to it after reading something else. These are inline because
 * CATCH may have no stack left to call them. */
struct source_text {
    const char *text;
    cell length, position;
};

static inline __attribute__((always_inline)) struct source_text
source_save(void)
{
    return (struct source_text){ source, source_length, source_position };
}

static inline __attribute__((always_inline)) void
source_restore(struct source_text saved)
{
    source = saved.text;
    source_length = saved.length;
    source_position = saved.position;
}

extern cell base;

/* Returns the text up to a delimiter, and moves past the delimiter. */
const char *parse(char delimiter, cell *length);

/* Returns the next word of the text. The length is 0 at the end. */
const char *parse_name(cell *length);
struct word *parse_word(void);
bool parse_number(const char *s, cell length, cell *value);
void print(const char *text, cell length);
void print_number(ucell value, bool negative, cell width);
char read_key(void);
cell read_line(char *line, cell size);

#endif
