/* The Forth system: an indirect threaded interpreter.
 *
 * Every word has a struct word, whose `code` function carries it out. The body
 * of a word defined in Forth is a list of pointers to other words, which
 * execute() steps through. The address of a struct word is what Forth calls
 * an execution token.
 *
 * Words and data that the user defines go in the dictionary, which only grows.
 * The rest of the language is in core.fs.
 *
 * Words defined in assembly run machine code from a separate area, because
 * memory is never both writable and executable. asm.fs is the assembler. */
#include <stdarg.h>
#include <stdbool.h>
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "display/graphics.h"
#include "display/transcript.h"
#include "drivers/disk.h"
#include "drivers/input.h"
#include "drivers/mouse.h"
#include "forth/forth.h"
#include "memory/memory.h"
#include "memory/paging.h"
#include "platform/acpi.h"
#include "platform/apic.h"

typedef int64_t cell;
typedef uint64_t ucell;

enum {
    IMMEDIATE = 1,              /* Runs even while compiling. */
    COMPILE_ONLY = 2,           /* Makes no sense outside a definition. */
    HIDDEN = 4,                 /* Still being defined. */
};

struct word {
    struct word *previous;
    void (*code)(struct word *self);
    cell *does;                 /* The code after DOES>, if any. */
    const char *name;
    uint32_t length;
    uint32_t flags;
    cell body[];
};

enum {
    STACK_PAGES = 4,
    DICTIONARY_PAGES = 4096,
    PROGRAM_PAGES = 256,
    CODE_PAGES = 256,
    CODE_ALIGNMENT = 16,
    LINE_SIZE = 256,
};

/* call.asm. Runs machine code with the given data stack, and returns what the
 * stack pointer is afterwards. */
cell *call_code(const void *code, cell *sp);

/* core.asm */
extern const char core_start[], core_end[];

static const struct framebuffer *display;

static struct word *latest;
static uint8_t *dictionary, *dictionary_end, *here;
static uint8_t *code_area, *code_here;      /* Machine code */

/* Both stacks grow down, between unmapped pages. Running off either end causes
 * a page fault, so that no word needs to check. */
static cell *stack_limit, *stack_base, *sp;
static cell *return_limit, *return_base, *rp;

static cell **ip;               /* The next cell to run in a definition. */

static cell compiling;          /* STATE */
static cell base = 10;
static struct word *assembler;  /* If set, reads the source instead of us. */

/* The text being interpreted */
static const char *source;
static cell source_length, source_position;

/* Between : and ; and what to go back to if the definition fails */
static bool defining;
static struct word *latest_before;
static uint8_t *here_before;
static cell *sp_before;

/* The program: every line entered at a prompt that defined something. Lines of
 * a definition count only once it is finished. */
static char *program;
static cell program_length, program_finished;
static ucell definition_changes;    /* Counts additions to the dictionary. */
static bool line_is_in_program;     /* LOAD has already added it. */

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

static inline void rpush(cell value)
{
    *(volatile cell *)--rp = value;
}

static inline cell rpop(void)
{
    return *(volatile cell *)rp++;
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
static const char *error_place;     /* Where in the source it happened. */

static _Noreturn void on_fault(const struct fault *fault);
static _Noreturn void restart(void);

static void forget_unfinished_definition(void)
{
    if (defining) {
        latest = latest_before;
        here = here_before;
    }
    defining = false;
    compiling = false;
    assembler = NULL;
}

/* Returns to the innermost CATCH, or to the prompt if there is none. */
static _Noreturn void throw(cell code)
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
 * visible at the prompt. */
static void begin_error(void)
{
    error_place = source + source_position;
    if (!catcher)
        leave_graphics();
    kprintf("\n");
}

enum { THROW_ERROR = -1, THROW_INTERRUPTED = -28 };

static _Noreturn void fail(const char *message)
{
    begin_error();
    kprintf("error: %s\n", message);
    throw(THROW_ERROR);
}

static void print(const char *text, cell length)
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

static void check_interrupted(void)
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

static void allot(cell size)
{
    if (size > dictionary_end - here)
        fail("dictionary full");
    if (size < dictionary - here)
        fail("cannot release that much");
    here += size;
    definition_changes++;
}

static void align_here(void)
{
    allot(-(ucell)here % sizeof(cell));
}

static void comma(cell value)
{
    cell *at = (cell *)here;

    allot(sizeof(cell));
    *at = value;
}

static struct word *create(const char *name, cell length,
                           void (*code)(struct word *))
{
    if (!length)
        fail("a name is missing");

    char *copy = (char *)here;
    allot(length);
    memcpy(copy, name, length);
    align_here();

    struct word *w = (struct word *)here;
    allot(sizeof(*w));
    *w = (struct word){ latest, code, NULL, copy, length, 0 };
    latest = w;
    return w;
}

static char lower(char c)
{
    return c >= 'A' && c <= 'Z' ? c + 32 : c;
}

static bool same_text(const char *a, cell length_a,
                      const char *b, cell length_b)
{
    if (length_a != length_b)
        return false;
    for (cell i = 0; i < length_a; i++)
        if (lower(a[i]) != lower(b[i]))
            return false;
    return true;
}

static struct word *find(const char *name, cell length)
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
static const char *parse(char delimiter, cell *length)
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
static const char *parse_name(cell *length)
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

static struct word *parse_word(void)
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

static bool parse_number(const char *s, cell length, cell *value)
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

static void print_number(ucell value, bool negative, cell width)
{
    char buffer[NUMBER_SIZE];
    char *start = format_number(buffer, value, negative);
    cell length = buffer + NUMBER_SIZE - start;

    for (; width > length; width--)
        console_put(' ');
    print(start, length);
}

/* ---- Inner interpreter: how the kinds of word run */

static void run_definition(struct word *self)
{
    rpush((cell)ip);
    ip = (cell **)self->body;
}

static void run_constant(struct word *self)
{
    push(self->body[0]);
}

static void run_created(struct word *self)
{
    push((cell)self->body);
}

static void run_does(struct word *self)
{
    push((cell)self->body);
    rpush((cell)ip);
    ip = (cell **)self->does;
}

/* The body has the address of the machine code, and its length. */
static void run_code(struct word *self)
{
    sp = call_code((void *)self->body[0], sp);
}

/* Runs a word to completion. A definition saves the NULL in `ip` as its return
 * address, so `ip` becomes NULL again when it is done. */
static void execute(struct word *w)
{
    cell **saved = ip;

    ip = NULL;
    w->code(w);
    while (ip) {
        check_interrupted();
        w = (struct word *)*ip++;
        w->code(w);
    }
    ip = saved;
}

/* ---- Words written in C. WORD(x) defines the function for a word; the table
 * further down gives it a name. */

#define WORD(id) static void id(struct word *self __attribute__((unused)))
#define BINARY(id, result) \
    WORD(id) { cell b = pop(), a = pop(); push(result); }
#define UNARY(id, result) WORD(id) { cell a = pop(); push(result); }

/* Stack */
WORD(w_dup)    { cell a = pop(); push(a); push(a); }
WORD(w_drop)   { pop(); }
WORD(w_swap)   { cell b = pop(), a = pop(); push(b); push(a); }
WORD(w_over)   { cell b = pop(), a = pop(); push(a); push(b); push(a); }
WORD(w_nip)    { cell b = pop(); pop(); push(b); }
WORD(w_rot)    { cell c = pop(), b = pop(), a = pop();
                 push(b); push(c); push(a); }
WORD(w_minus_rot) { cell c = pop(), b = pop(), a = pop();
                    push(c); push(a); push(b); }
WORD(w_2dup)   { cell b = pop(), a = pop();
                 push(a); push(b); push(a); push(b); }
WORD(w_2drop)  { pop(); pop(); }
WORD(w_question_dup) { cell a = pop(); push(a); if (a) push(a); }
WORD(w_pick)   { ucell n = pop(); push(((volatile cell *)sp)[n]); }
WORD(w_depth)  { push(stack_base - sp); }
WORD(w_to_r)   { rpush(pop()); }
WORD(w_r_from) { push(rpop()); }
WORD(w_r_fetch) { cell a = rpop(); rpush(a); push(a); }

/* Arithmetic. Division rounds towards zero. */
BINARY(w_add, a + b)
BINARY(w_subtract, a - b)
BINARY(w_multiply, a * b)
BINARY(w_divide, a / b)
BINARY(w_mod, a % b)
BINARY(w_u_divide, (ucell)a / (ucell)b)
BINARY(w_u_mod, (ucell)a % (ucell)b)
UNARY(w_negate, -a)
BINARY(w_and, a & b)
BINARY(w_or, a | b)
BINARY(w_xor, a ^ b)
UNARY(w_invert, ~a)
BINARY(w_lshift, (ucell)b > 63 ? 0 : (cell)((ucell)a << b))
BINARY(w_rshift, (ucell)b > 63 ? 0 : (cell)((ucell)a >> b))
UNARY(w_2_slash, a >> 1)

/* a * b / c with a 128-bit product. The CPU raises a divide error if the
 * quotient does not fit. */
WORD(w_star_slash_mod)
{
    cell c = pop(), b = pop(), a = pop(), high;

    __asm__ volatile("imulq %3; idivq %4"
                     : "=a"(a), "=&d"(high) : "0"(a), "r"(b), "r"(c) : "cc");
    push(high);
    push(a);
}

/* Comparison. True is -1, so that the bitwise words also work on flags. */
BINARY(w_equal, -(a == b))
BINARY(w_not_equal, -(a != b))
BINARY(w_less, -(a < b))
BINARY(w_greater, -(a > b))
BINARY(w_u_less, -((ucell)a < (ucell)b))
BINARY(w_u_greater, -((ucell)a > (ucell)b))
UNARY(w_zero_equal, -(a == 0))
UNARY(w_zero_less, -(a < 0))

/* Memory */
#define FETCH(id, type) UNARY(id, *(volatile type *)a)
#define STORE(id, type) \
    WORD(id) { cell a = pop(), v = pop(); *(volatile type *)a = v; }
FETCH(w_fetch, cell)
FETCH(w_l_fetch, uint32_t)
FETCH(w_w_fetch, uint16_t)
FETCH(w_c_fetch, uint8_t)
STORE(w_store, cell)
STORE(w_l_store, uint32_t)
STORE(w_w_store, uint16_t)
STORE(w_c_store, uint8_t)
WORD(w_plus_store) { cell a = pop(), n = pop(); *(volatile cell *)a += n; }
WORD(w_move)
{
    cell n = pop(), to = pop(), from = pop();
    if (n > 0)
        memmove((void *)to, (void *)from, n);
}
WORD(w_fill)
{
    cell c = pop(), n = pop(), a = pop();
    if (n > 0)
        memset((void *)a, c, n);
}

/* Dictionary */
WORD(w_here)   { push((cell)here); }
WORD(w_allot)  { allot(pop()); }
WORD(w_align)  { align_here(); }
WORD(w_comma)  { comma(pop()); }
WORD(w_c_comma) { cell c = pop(); uint8_t *at = here; allot(1); *at = c; }
WORD(w_unused) { push(dictionary_end - here); }
UNARY(w_to_body, (cell)((struct word *)a)->body)

static void create_parsed(void (*code)(struct word *))
{
    cell length;
    const char *name = parse_name(&length);

    create(name, length, code);
}
WORD(w_create)   { create_parsed(run_created); }
WORD(w_variable) { create_parsed(run_created); comma(0); }
WORD(w_constant) { cell v = pop(); create_parsed(run_constant); comma(v); }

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

/* Compiling */
static struct word *primitive(void (*code)(struct word *));

static void compile(void (*code)(struct word *))
{
    comma((cell)primitive(code));
}

WORD(w_exit)   { ip = (cell **)rpop(); }
WORD(w_literal_run) { push((cell)*ip++); }
WORD(w_branch) { ip = (cell **)*ip; }
WORD(w_zero_branch) { if (pop()) ip++; else ip = (cell **)*ip; }
WORD(w_execute) { struct word *w = (struct word *)pop(); w->code(w); }
WORD(w_compile_comma) { comma(pop()); }

WORD(w_literal)
{
    cell value = pop();

    compile(w_literal_run);
    comma(value);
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
    compile(w_exit);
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
    create_parsed(run_code);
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
    if ((ucell)length + sizeof(trap) + CODE_ALIGNMENT >
        (ucell)(code_area + CODE_PAGES * PAGE_SIZE - code_here))
        fail("there is no room for more machine code");

    comma((cell)code_here);
    comma(length);

    set_executable(code_area, CODE_PAGES, false);
    memcpy(code_here, code, length);
    memcpy(code_here + length, trap, sizeof(trap));
    set_executable(code_area, CODE_PAGES, true);

    code_here += length + sizeof(trap);
    code_here += -(ucell)code_here % CODE_ALIGNMENT;
    latest->flags &= ~HIDDEN;
    defining = false;
    compiling = false;
    assembler = NULL;
}
WORD(w_code_origin) { push((cell)code_here); }
UNARY(w_is_code, -(cell)(((struct word *)a)->code == run_code))

WORD(w_does_run)
{
    latest->code = run_does;
    latest->does = (cell *)ip;
    ip = (cell **)rpop();
}
WORD(w_does)      { compile(w_does_run); }
WORD(w_immediate) { latest->flags |= IMMEDIATE;
                    definition_changes++; }
WORD(w_compile_only) { latest->flags |= COMPILE_ONLY;
                       definition_changes++; }
WORD(w_left_bracket)  { compiling = false; }
WORD(w_right_bracket) { compiling = true; }
WORD(w_recurse)   { comma((cell)latest); }
WORD(w_tick)      { push((cell)parse_word()); }

WORD(w_postpone)
{
    struct word *w = parse_word();

    if (w->flags & IMMEDIATE) {
        comma((cell)w);
    } else {
        compile(w_literal_run);
        comma((cell)w);
        compile(w_compile_comma);
    }
}

/* Counted loops keep the limit and the index on the return stack. */
WORD(w_do)
{
    cell index = pop(), limit = pop();

    rpush(limit);
    rpush(index);
}
WORD(w_question_do)
{
    cell index = pop(), limit = pop();

    if (index == limit) {
        ip = (cell **)*ip;
    } else {
        rpush(limit);
        rpush(index);
        ip++;
    }
}
static void loop_step(cell step)
{
    cell index = rpop(), limit = rpop();
    cell distance = index - limit;

    /* Done when the index crosses from limit - 1 to limit or back. */
    if (((distance ^ (distance + step)) & (distance ^ step)) < 0) {
        ip++;
    } else {
        rpush(limit);
        rpush(index + step);
        ip = (cell **)*ip;
    }
}
WORD(w_loop)      { loop_step(1); }
WORD(w_plus_loop) { loop_step(pop()); }
WORD(w_unloop)    { rpop(); rpop(); }
WORD(w_i)         { push(((volatile cell *)rp)[0]); }
WORD(w_j)         { push(((volatile cell *)rp)[2]); }

/* Source text */
WORD(w_backslash) { cell length; parse('\n', &length); }
WORD(w_paren)     { cell length; parse(')', &length); }
WORD(w_parse)
{
    cell length;
    const char *text = parse(pop(), &length);

    push((cell)text);
    push(length);
}
WORD(w_char)
{
    cell length;
    const char *name = parse_name(&length);

    if (!length)
        fail("a character is missing");
    push(*name);
}
WORD(w_string_run)
{
    cell length = (cell)*ip++;

    push((cell)ip);
    push(length);
    ip += (length + sizeof(cell) - 1) / sizeof(cell);
}
WORD(w_s_quote)
{
    cell length;
    const char *text = parse('"', &length);

    if (compiling) {
        compile(w_string_run);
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

WORD(w_parse_name)
{
    cell length;
    const char *name = parse_name(&length);

    push((cell)name);
    push(length);
}
WORD(w_source) { push((cell)source); push(source_length); }

/* TEXT>N ( text length -- n true | false ) */
WORD(w_text_to_number)
{
    cell length = pop(), value;
    bool valid = parse_number((const char *)pop(), length, &value);

    if (valid)
        push(value);
    push(-(cell)valid);
}

/* WORD-VALUE ( name length -- n true | false ) gives the value of a constant,
 * the address of a variable, or the address of machine code. */
WORD(w_word_value)
{
    cell length = pop();
    const struct word *w = find((const char *)pop(), length);

    if (w && (w->code == run_constant || w->code == run_code))
        push(w->body[0]);
    else if (w && w->code == run_created)
        push((cell)w->body);
    else
        w = NULL;
    push(-(cell)(w != NULL));
}

/* Compares two texts, taking upper and lower case as the same. */
WORD(w_text_equal)
{
    cell length_b = pop();
    const char *b = (const char *)pop();
    cell length_a = pop();
    const char *a = (const char *)pop();

    push(-(cell)same_text(a, length_a, b, length_b));
}

/* SCAN ( text length char -- text length ) skips to the first such character. */
WORD(w_scan)
{
    char c = pop();
    cell length = pop();
    const volatile char *text = (const volatile char *)pop();

    while (length > 0 && *text != c)
        text++, length--;
    push((cell)text);
    push(length);
}
WORD(w_count_char)
{
    char c = pop();
    cell length = pop(), count = 0;
    const volatile char *text = (const volatile char *)pop();

    while (length-- > 0)
        count += *text++ == c;
    push(count);
}

/* Variables of the system */
WORD(w_definition_changes) { push((cell)&definition_changes); }
WORD(w_error_place) { push((cell)error_place); }
WORD(w_state) { push((cell)&compiling); }
WORD(w_base)  { push((cell)&base); }
WORD(w_to_in) { push((cell)&source_position); }

/* Input and output */
static char read_key(void)
{
    char c = input_get();

    check_interrupted();
    return c;
}

static cell read_line(char *line, cell size)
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

WORD(w_key)          { push(read_key()); }
WORD(w_key_question) { push(-(cell)input_ready()); }
WORD(w_accept)  { cell size = pop(); char *line = (char *)pop();
                  push(read_line(line, size)); }
WORD(w_emit)    { console_put(pop()); }
WORD(w_type)    { cell length = pop(); print((const char *)pop(), length); }
WORD(w_cr)      { console_put('\n'); }
WORD(w_page)    { console_clear(); }
WORD(w_dot)     { cell a = pop(); print_number(a, a < 0, 0);
                  console_put(' '); }
WORD(w_u_dot)   { print_number(pop(), false, 0); console_put(' '); }
WORD(w_dot_r)   { cell width = pop(), a = pop();
                  print_number(a, a < 0, width); }
WORD(w_u_dot_r) { cell width = pop(); print_number(pop(), false, width); }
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

WORD(w_capture) { console_capture(pop()); }
WORD(w_transcript)
{
    uint32_t length;
    const char *text = transcript_line(pop(), &length);

    push((cell)text);
    push(length);
}
WORD(w_transcript_lines) { push(transcript_count()); }
WORD(w_transcript_width) { push(TRANSCRIPT_COLUMNS); }

/* Graphics */
WORD(w_box)
{
    cell height = pop(), width = pop(), y = pop(), x = pop();
    graphics_box(pop(), x, y, width, height);
}
WORD(w_draw_text)
{
    cell y = pop(), x = pop(), colour = pop(), length = pop();
    graphics_text((const char *)pop(), length, colour, x, y);
}
WORD(w_canvas)
{
    if (!graphics_use_canvas(pop()))
        fail("there is no screen, or no memory for a canvas");
}
WORD(w_canvas_question) { push(-(cell)graphics_canvas_in_use()); }
WORD(w_show) { graphics_show(); }
WORD(w_mouse)
{
    struct mouse m = mouse_state();

    push(m.x);
    push(m.y);
    push(m.buttons);
}

WORD(w_mouse_wheel) { push(mouse_wheel()); }

/* Hardware */
WORD(w_ms)
{
    cell duration = pop();

    for (uint64_t start = uptime_ms();
         (cell)(uptime_ms() - start) < duration;) {
        wait_for_interrupt();
        check_interrupted();
    }
}
WORD(w_uptime)     { push(uptime_ms()); }
UNARY(w_port_c_fetch, inb(a))
WORD(w_port_c_store) { cell port = pop(); outb(port, pop()); }
UNARY(w_pages, (cell)pages_alloc(a))
WORD(w_free_pages)
{
    cell count = pop(), address = pop();

    if (!pages_in_use((void *)address, count))
        fail("those pages are not allocated");
    pages_free((void *)address, count);
}
WORD(w_pages_free) { push(pages_available()); }
WORD(w_map_device)
{
    cell size = pop(), address = pop();

    push((cell)map_device(address, size));
}
WORD(w_screen)        { push((cell)display->pixels); }
WORD(w_screen_width)  { push(display->width); }
WORD(w_screen_height) { push(display->height); }
WORD(w_screen_stride) { push(display->stride); }

/* Disk. Sizes are in bytes, and the place on the disk is a sector number. */
WORD(w_disk_size) { push(disk_sectors()); }
WORD(w_disk_read)
{
    cell sector = pop(), size = pop();
    if (!disk_read((void *)pop(), size, sector))
        fail("cannot read from the disk");
}
WORD(w_disk_write)
{
    cell sector = pop(), size = pop();
    if (!disk_write((const void *)pop(), size, sector))
        fail("cannot write to the disk");
}
WORD(w_checksum)
{
    cell length = pop();
    const volatile uint8_t *text = (const volatile uint8_t *)pop();
    uint32_t hash = 2166136261u;        /* FNV-1a */

    for (cell i = 0; i < length; i++)
        hash = (hash ^ text[i]) * 16777619u;
    push(hash);
}

WORD(w_shutdown)
{
    acpi_power_off();
    fail("this computer cannot be turned off by software");
}
WORD(w_reboot)        { cpu_reset(); }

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
                compile(w_literal_run);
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

static void add_to_program(const char *text, cell length)
{
    if (length > PROGRAM_PAGES * (cell)PAGE_SIZE - program_length)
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
WORD(w_program_text)  { push((cell)program); push(program_finished); }
WORD(w_clear_program) { program_length = program_finished = 0; }
WORD(w_add_to_program)
{
    cell length = pop();
    add_to_program((const char *)pop(), length);
    line_is_in_program = true;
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
WORD(w_abort)    { throw(THROW_ERROR); }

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

static struct word primitives[] = {
#define ENTRY(text, function, attributes) \
    { .name = text, .length = sizeof(text) - 1, .code = function, \
      .flags = attributes }
#define P(text, function) ENTRY(text, function, 0)
#define C(text, function) ENTRY(text, function, COMPILE_ONLY)
#define I(text, function) ENTRY(text, function, IMMEDIATE)
#define IC(text, function) ENTRY(text, function, IMMEDIATE | COMPILE_ONLY)
    P("dup", w_dup), P("drop", w_drop), P("swap", w_swap), P("over", w_over),
    P("nip", w_nip), P("rot", w_rot), P("-rot", w_minus_rot),
    P("2dup", w_2dup), P("2drop", w_2drop), P("?dup", w_question_dup),
    P("pick", w_pick), P("depth", w_depth),
    C(">r", w_to_r), C("r>", w_r_from), C("r@", w_r_fetch),

    P("+", w_add), P("-", w_subtract), P("*", w_multiply), P("/", w_divide),
    P("mod", w_mod), P("u/", w_u_divide), P("umod", w_u_mod),
    P("*/mod", w_star_slash_mod), P("negate", w_negate),
    P("and", w_and), P("or", w_or), P("xor", w_xor), P("invert", w_invert),
    P("lshift", w_lshift), P("rshift", w_rshift), P("2/", w_2_slash),

    P("=", w_equal), P("<>", w_not_equal), P("<", w_less), P(">", w_greater),
    P("u<", w_u_less), P("u>", w_u_greater),
    P("0=", w_zero_equal), P("0<", w_zero_less),

    P("@", w_fetch), P("!", w_store), P("l@", w_l_fetch), P("l!", w_l_store),
    P("w@", w_w_fetch), P("w!", w_w_store),
    P("c@", w_c_fetch), P("c!", w_c_store),
    P("+!", w_plus_store), P("move", w_move), P("fill", w_fill),

    P("here", w_here), P("allot", w_allot), P("align", w_align),
    P(",", w_comma), P("c,", w_c_comma), P("unused", w_unused),
    P(">body", w_to_body), P("create", w_create), P("variable", w_variable),
    P("constant", w_constant), P("words", w_words),

    P(":", w_colon), IC(";", w_semicolon), C("exit", w_exit),
    C("(literal)", w_literal_run), IC("literal", w_literal),
    C("branch", w_branch), C("0branch", w_zero_branch),
    P("execute", w_execute), P("compile,", w_compile_comma),
    P("start-code", w_start_code), P("finish-code", w_finish_code),
    P("code-origin", w_code_origin), P("code?", w_is_code),
    IC("does>", w_does), C("(does>)", w_does_run),
    P("immediate", w_immediate), P("compile-only", w_compile_only),
    I("[", w_left_bracket), P("]", w_right_bracket),
    IC("recurse", w_recurse), P("'", w_tick), IC("postpone", w_postpone),

    C("(do)", w_do), C("(?do)", w_question_do), C("(loop)", w_loop),
    C("(+loop)", w_plus_loop), C("unloop", w_unloop), C("i", w_i),
    C("j", w_j),

    I("\\", w_backslash), I("(", w_paren), P("parse", w_parse),
    P("char", w_char), I("s\"", w_s_quote), C("(s\")", w_string_run),
    P("state", w_state), P("base", w_base), P(">in", w_to_in),
    P("parse-name", w_parse_name), P("text=", w_text_equal),
    P("source", w_source), P("text>n", w_text_to_number),
    P("word-value", w_word_value), P("error-about", w_error_about),
    P("error", w_error), P("interpret-line", w_interpret_line),
    P("program-text", w_program_text), P("clear-program", w_clear_program),
    P("add-to-program", w_add_to_program),
    P("evaluate", w_evaluate), P("abort", w_abort),
    P("error-place", w_error_place),
    P("definition-changes", w_definition_changes),
    P("scan", w_scan), P("count-char", w_count_char),
    P("catch", w_catch), P("throw", w_throw),

    P("key", w_key), P("key?", w_key_question), P("accept", w_accept),
    P("emit", w_emit), P("type", w_type), P("cr", w_cr), P("page", w_page),
    P(".", w_dot), P("u.", w_u_dot), P(".r", w_dot_r), P("u.r", w_u_dot_r),
    P(".s", w_dot_s),

    P("n>text", w_number_to_text),
    P("capture", w_capture), P("transcript", w_transcript),
    P("transcript-lines", w_transcript_lines),
    P("transcript-width", w_transcript_width),
    P("canvas?", w_canvas_question), P("box", w_box), P("draw-text", w_draw_text), P("canvas", w_canvas),
    P("show", w_show), P("mouse", w_mouse),
    P("mouse-wheel", w_mouse_wheel),

    P("ms", w_ms), P("uptime", w_uptime),
    P("port-c@", w_port_c_fetch), P("port-c!", w_port_c_store),
    P("pages", w_pages), P("free-pages", w_free_pages),
    P("pages-free", w_pages_free), P("map-device", w_map_device),
    P("screen", w_screen), P("screen-width", w_screen_width),
    P("screen-height", w_screen_height), P("screen-stride", w_screen_stride),
    P("disk-size", w_disk_size), P("disk-read", w_disk_read),
    P("disk-write", w_disk_write), P("checksum", w_checksum),
    C("(reboot)", w_reboot), C("(shutdown)", w_shutdown),
};
enum { PRIMITIVE_COUNT = sizeof(primitives) / sizeof(primitives[0]) };

static struct word *primitive(void (*code)(struct word *))
{
    for (int i = 0; i < PRIMITIVE_COUNT; i++)
        if (primitives[i].code == code)
            return &primitives[i];
    panic("forth: a word is missing from the table");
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

static _Noreturn void restart(void)
{
    leave_graphics();
    sp = stack_base;
    rp = return_base;
    ip = NULL;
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
    set_executable(code_area, CODE_PAGES, true);
    cpu_set_stoppable_code(code_area, CODE_PAGES * PAGE_SIZE,
                           &input_interrupted);

    for (int i = 0; i < PRIMITIVE_COUNT; i++) {
        primitives[i].previous = latest;
        latest = &primitives[i];
    }

    cpu_set_fault_handler(on_fault);
    evaluate(core_start, core_end - core_start);
    kprintf("\nForth is ready. Type words for a list of commands, or gui.\n");
    static const char startup[] = "run-startup";
    evaluate(startup, sizeof(startup) - 1);
    prompt();
}
