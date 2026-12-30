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
    WORDLIST_PAGES = 256,       /* and of each other one */
    CODE_BLOCKS = 16,
    CODE_BLOCK_PAGES = 16,
    CODE_PAGES = CODE_BLOCKS * CODE_BLOCK_PAGES,
    CODE_ALIGNMENT = 16,
    LONGEST_CODE = 16384,       /* MAX-CODE in asm.fs */
};
static const uint8_t trap[] = { 0x0f, 0x0b };       /* ud2 */
enum { CODE_EXTRA = sizeof(trap) + CODE_ALIGNMENT };

static struct wordlist root;
struct wordlist *current_list = &root;
struct wordlist *line_wordlist;

static uint8_t *code_area;
static const struct wordlist *block_owner[CODE_BLOCKS];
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

void allot(cell size)
{
    if (size > current_list->end - current_list->here)
        fail("dictionary full");
    if (size < current_list->start - current_list->here)
        fail("cannot release that much");
    current_list->here += size;
    definition_changes++;
}

void align_here(void)
{
    allot(-(ucell)current_list->here % sizeof(cell));
}

void comma(cell value)
{
    cell *at = (cell *)current_list->here;

    allot(sizeof(cell));
    *at = value;
}

static struct word *create(const char *name, cell length, const void *code)
{
    if (!length)
        fail("a name is missing");

    char *copy = (char *)current_list->here;
    allot(length);
    memcpy(copy, name, length);
    align_here();

    struct word *w = (struct word *)current_list->here;
    allot(sizeof(*w));
    *w = (struct word){ .previous = current_list->latest, .code = code, .name = copy,
                        .length = length };
    current_list->latest = w;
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
    for (const struct wordlist *l = current_list; l; l = l->parent) {
        struct word *w = find_in(l, name, length);
        if (w)
            return w;
    }
    return NULL;
}

void forget_unfinished_definition(void)
{
    /* An error while copying machine code must not disable all of it. */
    if (code_area_open)
        open_code_area(false);
    if (defining) {
        current_list->latest = latest_before;
        current_list->here = here_before;
    }
    defining = false;
    compiling = false;
    assembler = NULL;
}

static void check_not_defining(void)
{
    if (defining)
        fail("already in a definition; end it with ;");
}

/* Reads a name and starts a word, which stays hidden until it is finished. */
static void begin_definition(const void *code)
{
    check_not_defining();
    here_before = current_list->here;
    latest_before = current_list->latest;
    defining = true;
    create_parsed(code);
    current_list->latest->flags |= HIDDEN;
    compiling = true;
}

static void end_definition(cell length)
{
    current_list->latest->code_length = length;
    current_list->latest->flags &= ~HIDDEN;
    defining = false;
    compiling = false;
    assembler = NULL;
}

WORD(w_colon)
{
    begin_definition(run_definition);
    sp_before = sp;
}

WORD(w_semicolon)
{
    if (!defining)
        fail("there is no definition to end");
    if (sp != sp_before)
        fail("unfinished IF, DO, BEGIN or similar in this definition");
    comma((cell)&word_exit);
    end_definition(current_list->here - (uint8_t *)current_list->latest->body);
}

/* Makes sure that the longest code fits, because the assembler has to know from
 * the start where the code will be. */
static void find_code_room(void)
{
    if (current_list->code_end - current_list->code_here >= LONGEST_CODE + CODE_EXTRA)
        return;
    for (int i = 0; i < CODE_BLOCKS; i++) {
        if (block_owner[i])
            continue;
        block_owner[i] = current_list;
        current_list->code_here = code_area + i * CODE_BLOCK_PAGES * PAGE_SIZE;
        current_list->code_end = current_list->code_here + CODE_BLOCK_PAGES * PAGE_SIZE;
        return;
    }
    fail("there is no room for more machine code");
}

/* START-CODE ( xt "name" -- ) begins a word in machine code. Until FINISH-CODE,
 * the given word gets to read the source. */
WORD(w_start_code)
{
    check_not_defining();
    find_code_room();
    begin_definition(run_user);
    assembler = (struct word *)pop();
}

/* FINISH-CODE ( address length -- ) */
WORD(w_finish_code)
{
    cell length = pop();
    const void *code = (const void *)pop();

    if (!assembler)
        fail("there is no code to end");
    /* As an unsigned number, a negative length is too long as well. */
    ucell room = current_list->code_end - current_list->code_here;
    if ((ucell)length > room - CODE_EXTRA)
        fail("there is no room for more machine code");

    uint8_t *to = current_list->code_here;
    comma((cell)to);
    open_code_area(true);
    memcpy(to, code, length);
    /* This catches code that does not return. */
    memcpy(to + length, trap, sizeof(trap));
    open_code_area(false);

    to += length + sizeof(trap);
    current_list->code_here = to + -(ucell)to % CODE_ALIGNMENT;
    current_list->latest->flags |= IS_CODE;
    end_definition(length);
}

/* ---- The tree of wordlists */

struct wordlist *next_wordlist(const struct wordlist *list)
{
    if (!list)
        return &root;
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

void enter_wordlist(struct wordlist *list)
{
    check_not_defining();
    if (list == current_list)
        return;
    current_list = list;
    definition_changes++;       /* The program needs this line, too. */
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
    root.start = root.here = require_pages(DICTIONARY_PAGES);
    root.end = root.start + DICTIONARY_PAGES * PAGE_SIZE;
    root.latest = last_built_in;

    code_area = require_pages(CODE_PAGES);
    open_code_area(false);
    cpu_set_stoppable_code(code_area, CODE_PAGES * PAGE_SIZE,
                           &input_interrupted);

    root.name = create_entry("forth", 5, &root);
}

/* WORDLIST ( "name" -- ) makes a list inside the current one, and enters it. */
WORD(w_wordlist)
{
    cell length;
    const char *name = parse_name(&length);

    check_not_defining();
    struct word *entry = create_entry(name, length, NULL);
    uint8_t *pages = pages_alloc(WORDLIST_PAGES);
    if (!pages) {
        current_list->latest = entry->previous;
        fail("there is not enough memory for another wordlist");
    }

    struct wordlist *list = (struct wordlist *)pages;
    *list = (struct wordlist){
        .here = pages + sizeof(*list), .end = pages + WORDLIST_PAGES * PAGE_SIZE,
        .start = pages + sizeof(*list), .parent = current_list,
        .next_sibling = current_list->first_child, .name = entry,
    };
    current_list->first_child = list;
    entry->body[0] = (cell)list;
    enter_wordlist(list);
}

static void check_not_root(void)
{
    if (current_list == &root)
        fail("this is the outermost wordlist");
}

WORD(w_end_wordlist)
{
    check_not_root();
    enter_wordlist(current_list->parent);
}

/* Takes a word out of the list that it is in. */
static void unlink_word(const struct word *w)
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
    for (;;) {
        while (at < end && (unsigned char)*at <= ' ')
            at++;
        if (at == end)
            return;
        const char *name = at;
        while (at < end && (unsigned char)*at > ' ')
            at++;

        struct word *w = find_in(current_list, name, at - name);
        if (!w)
            fail_name(name, at - name, "is not in this wordlist");
        unlink_word(w);
        w->previous = to->latest;
        to->latest = w;
        definition_changes++;
    }
}

WORD(w_export) { check_not_root(); move_words(current_list->parent); }
WORD(w_public) { check_not_root(); move_words(&root); }

static bool is_inside(const struct wordlist *list, const struct wordlist *branch)
{
    while (list && list != branch)
        list = list->parent;
    return list;
}

/* Whether an address is in the memory of a list. */
static bool is_in(const struct wordlist *list, const void *address)
{
    return (const uint8_t *)address >= (const uint8_t *)list &&
           (const uint8_t *)address < list->end;
}

/* Whether a definition in a list has yet to go on. Those that wait for another
 * are on the return stack. */
static bool is_running(const struct wordlist *list)
{
    if (is_in(list, ip))
        return true;
    for (const cell *at = rp; at < return_base; at++)
        if (is_in(list, (const void *)*at))
            return true;
    return false;
}

static void free_branch(struct wordlist *branch)
{
    for (struct wordlist *l = branch->first_child, *next; l; l = next) {
        next = l->next_sibling;
        free_branch(l);
    }
    for (int i = 0; i < CODE_BLOCKS; i++)
        if (block_owner[i] == branch)
            block_owner[i] = NULL;
    catch_replace_wordlist(branch, &root);
    if (line_wordlist == branch)
        line_wordlist = &root;
    pages_free(branch, WORDLIST_PAGES);
}

/* Removes the words that a list has from one outside of its branch, where EXPORT
 * put them. */
static void unlink_exported(const struct wordlist *from)
{
    for (struct wordlist *l = NULL; (l = next_wordlist(l));) {
        struct word **link = &l->latest;

        while (*link)
            if (is_in(from, *link))
                *link = (*link)->previous;
            else
                link = &(*link)->previous;
    }
}

/* FORGET ( "name" -- ) removes a list with everything in it, and frees its
 * memory. */
WORD(w_forget)
{
    struct word *entry = parse_word();
    struct wordlist *branch = (struct wordlist *)entry->body[0];

    check_not_defining();
    if (entry->code != run_wordlist)
        fail_name(entry->name, entry->length, "is not a wordlist");
    if (is_inside(current_list, branch))
        fail_name(entry->name, entry->length, "is in use; leave it first");
    for (struct wordlist *l = NULL; (l = next_wordlist(l));)
        if (is_inside(l, branch) && is_running(l))
            fail_name(entry->name, entry->length, "has a word that is running");

    for (struct wordlist *l = branch; l && is_inside(l, branch);
         l = next_wordlist(l))
        unlink_exported(l);
    unlink_word(branch->name);

    struct wordlist **link = &branch->parent->first_child;
    while (*link != branch)
        link = &(*link)->next_sibling;
    *link = branch->next_sibling;
    free_branch(branch);
    definition_changes++;
}

static void print_name(const struct word *w)
{
    print(w->name, w->length);
}

/* Prints the words that can be used now, the nearest first. */
WORD(w_words)
{
    for (const struct wordlist *l = current_list; l; l = l->parent) {
        console_put('\n');
        if (current_list != &root) {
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
        for (const struct wordlist *p = l->parent; p; p = p->parent)
            kprintf("  ");
        for (const struct word *w = l->latest; w; w = w->previous)
            count++;
        print_name(l->name);
        kprintf(": %ld words, %ld KiB%s", (long)count,
                (long)((l->here - l->start + 1023) / 1024),
                l == current_list ? " (current)" : "");
    }
    console_put('\n');
}
