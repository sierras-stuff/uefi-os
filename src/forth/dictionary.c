/* The dictionary: finding words and defining new ones.
 *
 * The dictionary is a tree of wordlists. Each has memory for its words and their
 * data, which only grows until the list is forgotten. Machine code from the
 * assembler, asm.fs, goes in a separate area, because memory is never both
 * writable and executable. Lists get that area in blocks, when they need it. */
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "drivers/input.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum {
    DICTIONARY_PAGES = 4096,       /* Memory for the words of the outermost list */
    CODE_BLOCKS = 16,
    CODE_BLOCK_PAGES = 16,
    CODE_PAGES = CODE_BLOCKS * CODE_BLOCK_PAGES,
    CODE_ALIGNMENT = 16,
    LONGEST_CODE = 16384,       /* MAX-CODE in asm.fs */
};
static const uint8_t trap[] = { 0x0f, 0x0b };       /* ud2 */
enum { CODE_EXTRA = sizeof(trap) + CODE_ALIGNMENT };

struct wordlist root_list;

static uint8_t *code_area;
static struct wordlist *block_owner[CODE_BLOCKS];
static bool code_area_open;     /* Writable, so nothing in it can run. */

/* Memory is never both writable and executable, so this switches the area for
 * machine code between the two. */
static void open_code_area(bool open)
{
    set_executable(code_area, CODE_PAGES, !open);
    code_area_open = open;
}

/* A list belongs to the task that has added to it, until that enters another one
 * or ends. Otherwise the numbers of CREATE TABLE 1 , 2 , could end up between
 * those of another task. */
void claim_wordlist(struct wordlist *list)
{
    if (list->writer == task)
        return;
    for (const struct task *t = task->next; t != task; t = t->next)
        if (t == list->writer && t->current_list == list)
            fail("another task is adding words to this wordlist");
    list->writer = task;
}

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

void align_here(void)
{
    allot(-(ucell)task->current_list->here % sizeof(cell));
}

void comma(cell value)
{
    cell *at = (cell *)task->current_list->here;

    allot(sizeof(cell));
    *at = value;
}

static struct word *create(const char *name, cell length, const void *code)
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
        if (!(w->flags & HIDDEN) &&
            same_text(w->name, w->length, name, length))
            return w;
    return NULL;
}

struct word *find(const char *name, cell length)
{
    for (const struct wordlist *l = task->current_list; l; l = l->parent) {
        struct word *w = find_in(l, name, length);
        if (w)
            return w;
    }
    return NULL;
}

void forget_unfinished_definition(struct task *t)
{
    /* An error while copying machine code must not disable all of it. */
    if (code_area_open)
        open_code_area(false);
    if (t->defining) {
        t->current_list->latest = t->latest_before;
        t->current_list->here = t->here_before;
    }
    t->defining = false;
    t->compiling = false;
    t->assembler = NULL;
}

void check_not_defining(void)
{
    if (task->defining)
        fail("already in a definition; end it with ;");
}

static bool others_define(bool only_code)
{
    for (const struct task *t = task->next; t != task; t = t->next)
        if (only_code ? t->assembler != NULL : t->defining)
            return true;
    return false;
}

void wait_for_definitions(bool only_code)
{
    while (others_define(only_code)) {
        if (task->alone)
            fail("another task is defining a word");
        wait_turn();
        check_interrupted();
    }
}

/* Reads a name and starts a word, which stays hidden until it is finished. */
static void begin_definition(const void *code)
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

static void end_definition(cell length)
{
    struct wordlist *list = task->current_list;

    list->latest->code_length = length;
    list->latest->flags &= ~HIDDEN;
    task->defining = false;
    task->compiling = false;
    task->assembler = NULL;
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
    comma((cell)&word_exit);
    end_definition(list->here - (uint8_t *)list->latest->body);
}

/* Makes sure that the longest code fits, because the assembler has to know from
 * the start where the code will be. */
static void find_code_room(void)
{
    struct wordlist *list = task->current_list;

    if (list->code_end - list->code_here >= LONGEST_CODE + CODE_EXTRA)
        return;
    for (int i = 0; i < CODE_BLOCKS; i++) {
        if (block_owner[i])
            continue;
        block_owner[i] = list;
        list->code_here = code_area + i * CODE_BLOCK_PAGES * PAGE_SIZE;
        list->code_end = list->code_here + CODE_BLOCK_PAGES * PAGE_SIZE;
        return;
    }
    fail("there is no room for more machine code");
}

bool is_code_address(uint64_t address)
{
    return address - (uint64_t)code_area < CODE_PAGES * PAGE_SIZE;
}

void free_code_blocks(const struct wordlist *list)
{
    for (int i = 0; i < CODE_BLOCKS; i++) {
        const uint8_t *start = code_area + i * CODE_BLOCK_PAGES * PAGE_SIZE;
        bool used = false;

        if (block_owner[i] != list)
            continue;
        for (const struct word *w = list->latest; w; w = w->previous)
            if (w->code == run_user && w->body[0] >= (cell)start &&
                w->body[0] < (cell)(start + CODE_BLOCK_PAGES * PAGE_SIZE))
                used = true;
        if (!used)
            block_owner[i] = NULL;
    }
}

/* START-CODE ( xt "name" -- ) begins a word in machine code. Until FINISH-CODE,
 * the given word gets to read the source. */
WORD(w_start_code)
{
    check_not_defining();
    wait_for_definitions(true);     /* The assembler has only one buffer. */
    find_code_room();
    begin_definition(run_user);
    task->assembler = (struct word *)pop();
}

/* FINISH-CODE ( address length -- ) */
WORD(w_finish_code)
{
    struct wordlist *list = task->current_list;
    cell length = pop();
    const void *code = (const void *)pop();

    if (!task->assembler)
        fail("there is no code to end");
    /* As an unsigned number, a negative length is too long as well. */
    ucell room = list->code_end - list->code_here;
    if ((ucell)length > room - CODE_EXTRA)
        fail("there is no room for more machine code");

    uint8_t *to = list->code_here;
    comma((cell)to);
    open_code_area(true);
    memcpy(to, code, length);
    /* This catches code that does not return. */
    memcpy(to + length, trap, sizeof(trap));
    open_code_area(false);

    to += length + sizeof(trap);
    list->code_here = to + -(ucell)to % CODE_ALIGNMENT;
    list->latest->flags |= IS_CODE;
    end_definition(length);
}

/* ---- The tree of wordlists */

struct wordlist *next_wordlist(const struct wordlist *list)
{
    if (!list)
        return &root_list;
    if (list->first_child)
        return list->first_child;
    while (list && !list->next_sibling)
        list = list->parent;
    return list ? list->next_sibling : NULL;
}

bool word_exists(const struct word *w)
{
    for (struct wordlist *l = NULL; (l = next_wordlist(l));)
        for (const struct word *other = l->latest; other;
             other = other->previous)
            if (other == w)
                return true;
    return false;
}

bool is_inside(const struct wordlist *list, const struct wordlist *branch)
{
    while (list && list != branch)
        list = list->parent;
    return list;
}

/* The address may be an old one, so look for it before using it. */
static bool is_inside_existing(const struct wordlist *list)
{
    for (struct wordlist *l = NULL; (l = next_wordlist(l));)
        if (l == list)
            return is_inside(l, &root_list);
    return false;
}

void enter_wordlist(struct wordlist *list)
{
    check_not_defining();
    if (list == task->current_list)
        return;
    if (!is_inside_existing(list))
        fail("this wordlist has been forgotten");
    task->current_list = list;
    task->definition_changes++; /* The program needs this line, too. */
}

/* Defines the word that enters a list. */
static struct word *create_entry(const char *name, cell length,
                                 struct wordlist *list)
{
    struct word *w = create(name, length, run_wordlist);

    comma((cell)list);
    return w;
}

void dictionary_init(void)
{
    root_list.start = root_list.here = require_pages(DICTIONARY_PAGES);
    root_list.end = root_list.start + DICTIONARY_PAGES * PAGE_SIZE;
    root_list.latest = last_built_in;

    code_area = require_pages(CODE_PAGES);
    open_code_area(false);
    cpu_set_stoppable_code(code_area, CODE_PAGES * PAGE_SIZE,
                           &stop_running);

    root_list.name = create_entry("forth", 5, &root_list);
}

/* WORDLIST ( "name" -- ) makes a list inside the current one, and enters it. */
WORD(w_wordlist)
{
    cell length;
    const char *name = parse_name(&length);

    check_not_defining();
    free_forgotten();           /* Some may have become unused since. */
    struct word *entry = create_entry(name, length, NULL);
    uint8_t *pages = pages_alloc(WORDLIST_PAGES);
    if (!pages) {
        task->current_list->latest = entry->previous;
        fail("there is not enough memory for another wordlist");
    }

    struct wordlist *list = (struct wordlist *)pages;
    *list = (struct wordlist){
        .here = pages + sizeof(*list), .end = pages + WORDLIST_PAGES * PAGE_SIZE,
        .start = pages + sizeof(*list), .parent = task->current_list,
        .next_sibling = task->current_list->first_child, .name = entry,
    };
    task->current_list->first_child = list;
    entry->body[0] = (cell)list;
    enter_wordlist(list);
}

static void check_not_root(void)
{
    if (task->current_list == &root_list)
        fail("this is the outermost wordlist");
}

WORD(w_end_wordlist)
{
    check_not_root();
    enter_wordlist(task->current_list->parent);
}

/* Takes a word out of the list that it is in. */
void unlink_word(const struct word *w)
{
    for (struct wordlist *l = NULL; (l = next_wordlist(l));)
        for (struct word **link = &l->latest; *link; link = &(*link)->previous)
            if (*link == w) {
                *link = w->previous;
                return;
            }
}

/* Moves the words named on the rest of the line to another list. They stay in
 * the memory of this one. */
static void move_words(struct wordlist *to)
{
    cell length;
    const char *at = parse('\n', &length), *end = at + length;

    check_not_defining();
    claim_wordlist(task->current_list);
    claim_wordlist(to);
    for (;;) {
        while (at < end && (unsigned char)*at <= ' ')
            at++;
        if (at == end)
            return;
        const char *name = at;
        while (at < end && (unsigned char)*at > ' ')
            at++;

        struct word *w = find_in(task->current_list, name, at - name);
        if (!w)
            fail_name(name, at - name, "is not in this wordlist");
        unlink_word(w);
        w->previous = to->latest;
        to->latest = w;
        task->definition_changes++;
    }
}

WORD(w_export) { check_not_root(); move_words(task->current_list->parent); }
WORD(w_public) { check_not_root(); move_words(&root_list); }

static void print_name(const struct word *w)
{
    print(w->name, w->length);
}

/* Prints the words that can be used now, the nearest first. */
WORD(w_words)
{
    for (const struct wordlist *l = task->current_list; l; l = l->parent) {
        console_put('\n');
        if (task->current_list != &root_list) {
            print_name(l->name);
            kprintf(": ");
        }
        for (const struct word *w = l->latest; w; w = w->previous) {
            /* Skip the internal words, such as (loop), but not the comment. */
            if ((w->length > 1 && w->name[0] == '(') || (w->flags & HIDDEN))
                continue;
            print_name(w);
            console_put(' ');
        }
    }
}

/* Prints the tree. */
WORD(w_wordlists)
{
    for (struct wordlist *l = NULL; (l = next_wordlist(l));) {
        cell count = 0;

        console_put('\n');
        if (!is_inside(l, &root_list)) {
            kprintf("forgotten, but still in use: ");
            for (const struct word *w = l->latest; w; w = w->previous) {
                print_name(w);
                console_put(' ');
            }
            continue;
        }
        for (const struct wordlist *p = l->parent; p; p = p->parent)
            kprintf("  ");
        for (const struct word *w = l->latest; w; w = w->previous)
            count++;
        print_name(l->name);
        kprintf(": %ld words, %ld KiB%s", (long)count,
                (long)((l->here - l->start + 1023) / 1024),
                l == task->current_list ? " (current)" : "");
    }
    console_put('\n');
}
