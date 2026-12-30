/* The dictionary: finding words and defining new ones, in the current wordlist.
 * wordlists.c and wordlists.fs have the tree of them, and code.c the words in machine code. */
#include <string.h>

#include "forth/internal.h"

void allot(cell size)
{
    struct wordlist *list = task->current_list;

    claim_wordlist(list);
    if (size > list->end - list->here)
        fail("dictionary full");
    if (size < list->start - list->here)
        fail("cannot release that much");
    list->here += size;
    task->definition_changes++;
}

/* The end of a text with zeros after it would look like an address to FORGET, which then
 * keeps the word that is there. No address ends in these bytes. */
void align_here(void)
{
    uint8_t *padding = task->current_list->here;
    cell size = -(ucell)padding % sizeof(cell);

    allot(size);
    memset(padding, 0xff, size);
}

void comma(cell value)
{
    cell *at = (cell *)task->current_list->here;

    allot(sizeof(cell));
    *at = value;
}

struct word *create(const char *name, cell length, const void *code)
{
    struct wordlist *list = task->current_list;

    if (!length)
        fail("a name is missing");

    char *copy = (char *)list->here;
    allot(length);
    memcpy(copy, name, length);
    align_here();

    struct word *w = (struct word *)list->here;
    allot(sizeof(*w));
    *w = (struct word){ .previous = list->latest, .code = code, .name = copy,
                        .length = length };
    list->latest = w;
    return w;
}

void create_parsed(const void *code)
{
    cell length;
    const char *name = parse_name(&length);

    create(name, length, code);
}

static struct word *find_in(const struct wordlist *list, const char *name,
                            cell length)
{
    for (struct word *w = list->latest; w; w = w->previous)
        if (w->length == length && !(w->flags & HIDDEN) &&
            same_text(w->name, length, name, length))
            return w;
    return NULL;
}

struct word *find(const char *name, cell length)
{
    const struct wordlist *l;

    for (cell i = 0; (l = nth_available(i)); i++) {
        struct word *w = find_in(l, name, length);
        if (w)
            return w;
    }
    return NULL;
}

struct word *find_anywhere(const char *name, cell length)
{
    struct word *found = NULL;

    /* The lists of users come before those of the system, as they are newer. */
    for (struct wordlist *l = NULL; (l = next_wordlist(l));) {
        struct word *w = l->name ? find_in(l, name, length) : NULL;
        if (w)
            found = w;
    }
    return found;
}

void forget_unfinished_definition(struct task *t)
{
    if (t->defining) {
        t->current_list->latest = t->latest_before;
        t->current_list->here = t->here_before;
    }
    t->defining = false;
    t->compiling = false;
    t->assembler = NULL;
    t->locals = NULL;
}

void check_not_defining(void)
{
    if (task->defining)
        fail("already in a definition; end it with ;");
}

static bool others_write_code(void)
{
    for (const struct task *t = task->next; t != task; t = t->next)
        if (t->assembler)
            return true;
    return false;
}

void wait_for_code(void)
{
    while (others_write_code()) {
        if (task->alone)
            fail("another task is defining a word");
        wait_turn();
        check_interrupted();
    }
}

void begin_definition(const void *code)
{
    struct wordlist *list = task->current_list;

    check_not_defining();
    task->here_before = list->here;
    task->latest_before = list->latest;
    task->defining = true;
    create_parsed(code);
    list->latest->flags |= HIDDEN;
    task->compiling = true;
}

void end_definition(cell length)
{
    struct wordlist *list = task->current_list;

    list->latest->code_length = length;
    list->latest->flags &= ~HIDDEN;
    task->defining = false;
    task->compiling = false;
    task->assembler = NULL;
    task->locals = NULL;
}

WORD(w_colon)
{
    begin_definition(run_definition);
    task->sp_before = task->sp;
}

WORD(w_semicolon)
{
    const struct wordlist *list = task->current_list;

    if (!task->defining)
        fail("there is no definition to end");
    if (task->sp != task->sp_before)
        fail("unfinished IF, DO, BEGIN or similar in this definition");
    compile_word(&word_exit);
    end_definition(list->here - (uint8_t *)list->latest->body);
}
