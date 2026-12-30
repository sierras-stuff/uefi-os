/* The Forth system: an indirect threaded interpreter.
 *
 * Every word has a struct word, whose `code` is the address of machine code that
 * carries it out. The body of a word defined in Forth is a list of pointers to
 * other words, which execute() steps through. The address of a struct word is
 * what Forth calls an execution token.
 *
 * words.asm has execute() and nearly all of the built-in words. This file has
 * the parts they share: the dictionary, reading source text, and errors. It also
 * has the outer interpreter, and the few words that consist mostly of these. The
 * rest of the language is in core.fs.
 *
 * Words and data that the user defines go in the dictionary, which only grows.
 * Machine code from the assembler, asm.fs, goes in a separate area, because
 * memory is never both writable and executable. */
#include <stdarg.h>
#include <stdbool.h>
#include <stddef.h>
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "display/graphics.h"
#include "drivers/input.h"
#include "forth/forth.h"
#include "memory/memory.h"
#include "memory/paging.h"

typedef int64_t cell;
typedef uint64_t ucell;

enum {
    IMMEDIATE = 1,              /* Runs even while compiling. */
    COMPILE_ONLY = 2,           /* Makes no sense outside a definition. */
    HIDDEN = 4,                 /* Still being defined. */
    IS_CODE = 8,                /* Other machine code can call it. */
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
/* words.asm uses these. */
_Static_assert(offsetof(struct word, code) == 8, "layout");
_Static_assert(offsetof(struct word, does) == 16, "layout");
_Static_assert(offsetof(struct word, flags) == 36, "layout");
_Static_assert(offsetof(struct word, body) == 40, "layout");
_Static_assert(offsetof(struct framebuffer, width) == 8, "layout");
_Static_assert(offsetof(struct framebuffer, height) == 12, "layout");
_Static_assert(offsetof(struct framebuffer, stride) == 16, "layout");

enum {
    STACK_PAGES = 4,
    DICTIONARY_PAGES = 4096,
    PROGRAM_PAGES = 256,
    CODE_PAGES = 256,
    CODE_ALIGNMENT = 16,
    LINE_SIZE = 256,
};

/* words.asm */
void execute(struct word *w);
bool same_text(const char *a, cell length_a, const char *b, cell length_b);
extern const uint8_t run_definition[], run_constant[], run_created[],
                     run_user[];
extern struct word word_exit, word_literal_run, word_string_run;
extern struct word *const last_built_in;

/* Used by words.asm */
_Noreturn void throw(cell code);
_Noreturn void fail(const char *message);
void print(const char *text, cell length);
void check_interrupted(void);
void allot(cell size);
void align_here(void);
void comma(cell value);
struct word *find(const char *name, cell length);
const char *parse(char delimiter, cell *length);
const char *parse_name(cell *length);
struct word *parse_word(void);
bool parse_number(const char *s, cell length, cell *value);
void print_number(ucell value, bool negative, cell width);
char read_key(void);
cell read_line(char *line, cell size);
void add_to_program(const char *text, cell length);
void create_parsed(const void *code);

/* core.asm */
extern const char core_start[], core_end[];

/* What is not static here is used by words.asm. */
const struct framebuffer *display;

struct word *latest;
uint8_t *dictionary_end, *here;
static uint8_t *dictionary;
uint8_t *code_here;             /* in the area for machine code */
static uint8_t *code_area;
static bool code_area_open;     /* Writable, so nothing in it can run. */

/* Both stacks grow down, between unmapped pages. Running off either end causes
 * a page fault, so that no word needs to check. */
cell *stack_base;
static cell *stack_limit, *return_limit, *return_base;

/* NASM knows sp and ip as registers, so these have other names there. While
 * words.asm runs, it has them in registers. */
cell *sp __asm__("forth_sp"), *rp __asm__("forth_rp");
cell **ip __asm__("forth_ip");  /* The next cell to run in a definition. */

cell compiling;                 /* STATE */
cell base = 10;
static struct word *assembler;  /* If set, reads the source instead of us. */

/* The text being interpreted */
const char *source;
cell source_length, source_position;

/* Between : and ; and what to go back to if the definition fails */
static bool defining;
static struct word *latest_before;
static uint8_t *here_before;
static cell *sp_before;

/* Whether to run the graphical desktop. If not, there is a text prompt. */
cell in_desktop;

/* The program: every line entered at a prompt that defined something. Lines of
 * a definition count only once it is finished. */
char *program;
cell program_length, program_finished;
ucell definition_changes;           /* Counts additions to the dictionary. */
bool line_is_in_program;            /* LOAD has already added it. */

/* ---- Stacks. The accesses are volatile so that each one really happens, and
 * can fault, before the stack pointer is used again. */

static inline void push(cell value)
{
    *(volatile cell *)--sp = value;
}

static inline cell pop(void)
{
    return *(volatile cell *)sp++;
}

/* ---- Errors */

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

static _Noreturn void on_fault(const struct fault *fault);
static _Noreturn void restart(void);

/* Memory is never both writable and executable, so this switches the area for
 * machine code between the two. */
static void open_code_area(bool open)
{
    set_executable(code_area, CODE_PAGES, !open);
    code_area_open = open;
}

static void forget_unfinished_definition(void)
{
    /* An error while copying machine code must not disable all of it. */
    if (code_area_open)
        open_code_area(false);
    if (defining) {
        latest = latest_before;
        here = here_before;
    }
    defining = false;
    compiling = false;
    assembler = NULL;
}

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

/* Goes back to plain text output on the screen. */
static void leave_graphics(void)
{
    console_capture(false);
    if (graphics_canvas_in_use()) {
        graphics_use_canvas(false);
        console_clear();
    }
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

enum { THROW_ERROR = -1, THROW_INTERRUPTED = -28 };

_Noreturn void fail(const char *message)
{
    begin_error();
    kprintf("error: %s\n", message);
    throw(THROW_ERROR);
}

void print(const char *text, cell length)
{
    for (cell i = 0; i < length; i++)
        console_put(text[i]);
}

static _Noreturn void fail_name(const char *name, cell length,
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
static _Noreturn void on_fault(const struct fault *fault)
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

/* ---- Dictionary */

void allot(cell size)
{
    if (size > dictionary_end - here)
        fail("dictionary full");
    if (size < dictionary - here)
        fail("cannot release that much");
    here += size;
    definition_changes++;
}

void align_here(void)
{
    allot(-(ucell)here % sizeof(cell));
}

void comma(cell value)
{
    cell *at = (cell *)here;

    allot(sizeof(cell));
    *at = value;
}

static struct word *create(const char *name, cell length, const void *code)
{
    if (!length)
        fail("a name is missing");

    char *copy = (char *)here;
    allot(length);
    memcpy(copy, name, length);
    align_here();

    struct word *w = (struct word *)here;
    allot(sizeof(*w));
    *w = (struct word){ .previous = latest, .code = code, .name = copy,
                        .length = length };
    latest = w;
    return w;
}

static char lower(char c)
{
    return c >= 'A' && c <= 'Z' ? c + 32 : c;
}

struct word *find(const char *name, cell length)
{
    for (struct word *w = latest; w; w = w->previous)
        if (!(w->flags & HIDDEN) &&
            same_text(w->name, w->length, name, length))
            return w;
    return NULL;
}

/* ---- Source text */

static bool at_end(void)
{
    return (ucell)source_position >= (ucell)source_length;
}

/* Returns the text up to a delimiter, and moves past the delimiter. */
const char *parse(char delimiter, cell *length)
{
    const char *start = source + source_position;

    *length = 0;
    while (!at_end() && source[source_position] != delimiter) {
        source_position++;
        ++*length;
    }
    if (!at_end())
        source_position++;
    return start;
}

static bool is_space(char c)
{
    return (unsigned char)c <= ' ';
}

/* Returns the next word of the text. The length is 0 at the end. */
const char *parse_name(cell *length)
{
    while (!at_end() && is_space(source[source_position]))
        source_position++;

    const char *start = source + source_position;
    *length = 0;
    while (!at_end() && !is_space(source[source_position])) {
        source_position++;
        ++*length;
    }
    if (!at_end())
        source_position++;
    return start;
}

struct word *parse_word(void)
{
    cell length;
    const char *name = parse_name(&length);

    if (!length)
        fail("a name is missing");
    struct word *w = find(name, length);
    if (!w)
        fail_name(name, length, "is not defined");
    return w;
}

/* ---- Numbers */

bool parse_number(const char *s, cell length, cell *value)
{
    ucell radix = base, result = 0;
    bool negative = false;

    if (length == 3 && s[0] == '\'' && s[2] == '\'') {
        *value = s[1];
        return true;
    }
    if (length && (*s == '$' || *s == '#' || *s == '%')) {
        radix = *s == '$' ? 16 : *s == '#' ? 10 : 2;
        s++, length--;
    } else if (length > 2 && s[0] == '0' && lower(s[1]) == 'x' &&
               radix < 34) {    /* otherwise X is a digit */
        radix = 16;
        s += 2, length -= 2;
    }
    if (length && *s == '-') {
        negative = true;
        s++, length--;
    }
    if (!length)
        return false;

    for (; length; s++, length--) {
        char c = lower(*s);
        ucell digit = c >= '0' && c <= '9' ? c - '0'
                    : c >= 'a' && c <= 'z' ? c - 'a' + 10 : 99;
        if (digit >= radix)
            return false;
        result = result * radix + digit;
    }
    *value = negative ? -result : result;
    return true;
}

/* Writes a number to the end of a buffer and returns where it starts. */
enum { NUMBER_SIZE = 65 };      /* 64 digits in base 2, and a sign */
static char *format_number(char *buffer, ucell value, bool negative)
{
    char *at = buffer + NUMBER_SIZE;

    if (base < 2 || base > 36) {
        base = 10;
        fail("BASE must be from 2 to 36; it is now 10");
    }
    if (negative)
        value = -value;
    do {
        *--at = "0123456789abcdefghijklmnopqrstuvwxyz"[value % base];
        value /= base;
    } while (value);
    if (negative)
        *--at = '-';
    return at;
}

void print_number(ucell value, bool negative, cell width)
{
    char buffer[NUMBER_SIZE];
    char *start = format_number(buffer, value, negative);
    cell length = buffer + NUMBER_SIZE - start;

    for (; width > length; width--)
        console_put(' ');
    print(start, length);
}

void create_parsed(const void *code)
{
    cell length;
    const char *name = parse_name(&length);

    create(name, length, code);
}

/* ---- Words written in C. They use push() and pop(). words.asm lists them. */

#define WORD(id) void id(void); void id(void)

WORD(w_words)
{
    console_put('\n');
    for (struct word *w = latest; w; w = w->previous) {
        /* Skip the internal words, such as (loop), but not the comment. */
        if ((w->length > 1 && w->name[0] == '(') || (w->flags & HIDDEN))
            continue;
        print(w->name, w->length);
        console_put(' ');
    }
}

WORD(w_colon)
{
    if (defining)
        fail("already in a definition; end it with ;");
    here_before = here;
    latest_before = latest;
    create_parsed(run_definition);
    latest->flags |= HIDDEN;
    defining = true;
    compiling = true;
    sp_before = sp;
}

WORD(w_semicolon)
{
    if (!defining)
        fail("there is no definition to end");
    if (sp != sp_before)
        fail("unfinished IF, DO, BEGIN or similar in this definition");
    comma((cell)&word_exit);
    latest->code_length = here - (uint8_t *)latest->body;
    latest->flags &= ~HIDDEN;
    defining = false;
    compiling = false;
}

/* START-CODE ( xt "name" -- ) begins a word in machine code. Until FINISH-CODE,
 * the given word gets to read the source. */
WORD(w_start_code)
{
    if (defining)
        fail("already in a definition; end it with ;");

    struct word *w = (struct word *)pop();
    here_before = here;
    latest_before = latest;
    defining = true;
    create_parsed(run_user);
    latest->flags |= HIDDEN;
    compiling = true;
    assembler = w;
}

/* FINISH-CODE ( address length -- ) */
WORD(w_finish_code)
{
    static const uint8_t trap[] = { 0x0f, 0x0b };       /* ud2 */
    cell length = pop();
    const void *code = (const void *)pop();

    if (!assembler)
        fail("there is no code to end");
    /* The trap catches code that does not return. */
    ucell room = code_area + CODE_PAGES * PAGE_SIZE - code_here;
    ucell extra = sizeof(trap) + CODE_ALIGNMENT;
    if (room < extra || (ucell)length > room - extra)   /* or negative */
        fail("there is no room for more machine code");

    comma((cell)code_here);
    open_code_area(true);
    memcpy(code_here, code, length);
    memcpy(code_here + length, trap, sizeof(trap));
    open_code_area(false);

    latest->code_length = length;
    latest->flags |= IS_CODE;
    code_here += length + sizeof(trap);
    code_here += -(ucell)code_here % CODE_ALIGNMENT;
    latest->flags &= ~HIDDEN;
    defining = false;
    compiling = false;
    assembler = NULL;
}

/* S" gives a text, or compiles code that will. */
WORD(w_s_quote)
{
    cell length;
    const char *text = parse('"', &length);

    if (compiling) {
        comma((cell)&word_string_run);
        comma(length);
        char *copy = (char *)here;
        allot(length);
        memcpy(copy, text, length);
        align_here();
    } else {
        push((cell)text);
        push(length);
    }
}

/* ---- Input and output */

char read_key(void)
{
    char c = input_get();

    check_interrupted();
    return c;
}

cell read_line(char *line, cell size)
{
    cell length = 0;

    for (;;) {
        console_show_cursor(true);
        char c = input_get();
        console_show_cursor(false);
        check_interrupted();

        if (c == '\n') {
            console_put(' ');
            return length;
        }
        if (c == '\b') {
            if (length) {
                length--;
                console_erase();
            }
        } else if (c == '\t' || (c >= ' ' && c <= '~')) {
            if (c == '\t')
                c = ' ';
            if (length < size) {
                line[length++] = c;
                console_put(c);
            }
        }
    }
}

WORD(w_dot_s)
{
    kprintf("<%ld> ", (long)(stack_base - sp));
    for (cell *at = stack_base; at-- > sp;) {
        print_number(*at, *at < 0, 0);
        console_put(' ');
    }
}

WORD(w_number_to_text)
{
    static char buffer[NUMBER_SIZE];
    cell a = pop();
    char *start = format_number(buffer, a, a < 0);

    push((cell)start);
    push(buffer + NUMBER_SIZE - start);
}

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
    const char *old_source = source;
    cell old_length = source_length, old_position = source_position;

    source = text;
    source_length = length;
    source_position = 0;
    interpret();
    source = old_source;
    source_length = old_length;
    source_position = old_position;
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

/* ---- Startup and the prompt */

static _Noreturn void prompt(void)
{
    static char line[LINE_SIZE];

    for (;;) {
        cell length = read_line(line, sizeof(line));

        interpret_line(line, length);
        kprintf(compiling ? " compiled\n" : " ok\n");
    }
}

#define RUN(command) evaluate(command, sizeof(command) - 1)

/* Goes on after an error that nothing caught. */
static _Noreturn void restart(void)
{
    sp = stack_base;
    rp = return_base;
    ip = NULL;
    if (in_desktop)
        RUN("run-desktop");
    leave_graphics();
    prompt();
}

static cell *new_stack(void)
{
    uint8_t *pages = pages_alloc(STACK_PAGES + 2);

    if (!pages)
        panic("forth: out of memory");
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

    dictionary = pages_alloc(DICTIONARY_PAGES);
    if (!dictionary)
        panic("forth: out of memory");
    dictionary_end = dictionary + DICTIONARY_PAGES * PAGE_SIZE;
    here = dictionary;

    program = pages_alloc(PROGRAM_PAGES);
    if (!program)
        panic("forth: out of memory");

    code_area = code_here = pages_alloc(CODE_PAGES);
    if (!code_area)
        panic("forth: out of memory");
    open_code_area(false);
    cpu_set_stoppable_code(code_area, CODE_PAGES * PAGE_SIZE,
                           &input_interrupted);

    latest = last_built_in;

    cpu_set_fault_handler(on_fault);
    evaluate(core_start, core_end - core_start);
    kprintf("\nForth is ready. Type words for a list of commands.\n");
    RUN("run-startup");
    RUN("start-desktop");       /* Returns if there is no screen. */
    leave_graphics();
    prompt();
}
