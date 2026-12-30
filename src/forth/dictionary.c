/* The dictionary: finding words and defining new ones.
 *
 * Words and data that the user defines go in the dictionary, which only grows.
 * Machine code from the assembler, asm.fs, goes in a separate area, because
 * memory is never both writable and executable. */
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "drivers/input.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum { DICTIONARY_PAGES = 4096, CODE_PAGES = 256, CODE_ALIGNMENT = 16 };

struct word *latest;
uint8_t *dictionary_end, *here;
static uint8_t *dictionary;
uint8_t *code_here;
static uint8_t *code_area;
static bool code_area_open;     /* Writable, so nothing in it can run. */

ucell definition_changes;
cell compiling;
struct word *assembler;

/* Between : and ; and what to go back to if the definition fails */
static bool defining;
static struct word *latest_before;
static uint8_t *here_before;
static cell *sp_before;

/* Memory is never both writable and executable, so this switches the area for
 * machine code between the two. */
static void open_code_area(bool open)
{
    set_executable(code_area, CODE_PAGES, !open);
    code_area_open = open;
}

void dictionary_init(void)
{
    dictionary = pages_alloc(DICTIONARY_PAGES);
    if (!dictionary)
        panic("forth: out of memory");
    dictionary_end = dictionary + DICTIONARY_PAGES * PAGE_SIZE;
    here = dictionary;

    code_area = code_here = pages_alloc(CODE_PAGES);
    if (!code_area)
        panic("forth: out of memory");
    open_code_area(false);
    cpu_set_stoppable_code(code_area, CODE_PAGES * PAGE_SIZE,
                           &input_interrupted);

    latest = last_built_in;
}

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

void create_parsed(const void *code)
{
    cell length;
    const char *name = parse_name(&length);

    create(name, length, code);
}

struct word *find(const char *name, cell length)
{
    for (struct word *w = latest; w; w = w->previous)
        if (!(w->flags & HIDDEN) &&
            same_text(w->name, w->length, name, length))
            return w;
    return NULL;
}

void forget_unfinished_definition(void)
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
