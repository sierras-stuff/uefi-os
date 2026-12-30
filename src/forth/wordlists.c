/* The dictionary is a tree of wordlists. Each has memory for its words and their
 * data, which only grows until the list is forgotten. */
#include "display/console.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum { DICTIONARY_PAGES = 4096 };  /* Memory for the words of the outermost list */

struct wordlist root_list;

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

void wordlists_init(void)
{
    root_list.start = root_list.here = require_pages(DICTIONARY_PAGES);
    root_list.end = root_list.start + DICTIONARY_PAGES * PAGE_SIZE;
    root_list.latest = last_built_in;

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
