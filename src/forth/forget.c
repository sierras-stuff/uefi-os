/* FORGET: removes a wordlist, but keeps the words that are still in use.
 *
 * No name of a forgotten list can be found any more, so nothing new can use its
 * words. What was defined before may still call them, though. So, as in garbage
 * collection, we search for addresses, starting with everything that is
 * certainly in use: the wordlists that are left, and the stacks of all tasks. A
 * forgotten word whose address turns up is in use, and what it contains is
 * searched as well. The memory of all others is freed, in whole pages.
 *
 * Nothing tells whether a number is an address. If it could be one, it counts,
 * so sometimes a word is kept without need, but none is freed that is in use.
 * Only memory from PAGES is not searched, since we do not know who has it. */
#include <string.h>

#include "cpu/cpu.h"
#include "forth/internal.h"
#include "memory/memory.h"

/* Addresses in data and in machine code can be anywhere, not only at multiples
 * of their size. */
typedef uint64_t __attribute__((aligned(1), may_alias)) any_u64;
typedef uint32_t __attribute__((aligned(1), may_alias)) any_u32;
typedef int32_t __attribute__((aligned(1), may_alias)) any_i32;

/* The range that has all forgotten lists, to rule out most numbers quickly */
static uint64_t lowest, highest;
static bool found;              /* a word that has yet to be searched */

static bool is_in(const struct wordlist *list, const void *address)
{
    return (const uint8_t *)address >= (const uint8_t *)list &&
           (const uint8_t *)address < list->end;
}

/* A word begins with its name and goes on to the name of the next. */
static uint64_t word_start(const struct word *w)
{
    return (uint64_t)w->name;
}

static uint64_t word_size(const struct word *w)
{
    return w->flags >> SIZE_SHIFT;
}

static void use(struct word *w)
{
    if (w->flags & IN_USE)
        return;
    w->flags |= IN_USE;
    found = true;
}

/* An address is that of a word if it is anywhere in it, or for `exact`, only if
 * it is that of the word itself or of its body. */
static void check_address(uint64_t address, bool exact)
{
    if (address < lowest || address >= highest)
        return;
    for (struct wordlist *l = root_list.next_sibling; l; l = l->next_sibling) {
        if (!is_in(l, (const void *)address))
            continue;
        for (struct word *w = l->latest; w; w = w->previous)
            if (address - word_start(w) < word_size(w)) {
                if (!exact || address == (uint64_t)w ||
                    address == (uint64_t)w->body)
                    use(w);
                return;
            }
        return;
    }
}

/* The same for an address of machine code. */
static void check_code_address(uint64_t address)
{
    if (!is_code_address(address))
        return;
    for (struct wordlist *l = root_list.next_sibling; l; l = l->next_sibling)
        for (struct word *w = l->latest; w; w = w->previous)
            if (w->code == run_user &&
                address - (uint64_t)w->body[0] < (uint64_t)w->code_length + 2)
                use(w);
}

/* Searches data. An address may be at any place, for example after a byte. But
 * the end of one number and the start of the next can easily look like an
 * address, too. So at odd places it has to be exact. */
static void search(const uint8_t *at, const uint8_t *end)
{
    for (; at + sizeof(uint64_t) <= end; at++) {
        uint64_t value = *(const any_u64 *)at;

        check_address(value, (uint64_t)at % sizeof(cell));
        check_code_address(value);
    }
}

static void search_cells(const cell *at, const cell *end)
{
    search((const uint8_t *)at, (const uint8_t *)end);
}

/* Machine code can also have addresses in 32 bits, and distances. The CPU counts
 * those from the end of the instruction, which can have a number of 1, 2 or 4
 * bytes after the distance. */
static void search_code(const struct word *w)
{
    const uint8_t *at = (const uint8_t *)w->body[0];
    const uint8_t *end = at + w->code_length;

    if (w->code != run_user)
        return;
    for (; at + sizeof(uint32_t) <= end; at++) {
        static const uint8_t extra[] = { 0, 1, 2, 4 };
        uint64_t next = (uint64_t)at + 4 + *(const any_i32 *)at;

        if (at + sizeof(uint64_t) <= end) {
            check_address(*(const any_u64 *)at, false);
            check_code_address(*(const any_u64 *)at);
        }
        check_address(*(const any_u32 *)at, false);
        for (unsigned i = 0; i < sizeof(extra); i++) {
            check_address(next + extra[i], false);
            check_code_address(next + extra[i]);
        }
    }
}

/* What one task uses. Returns false if we do not know.
 *
 * The return stack has the definitions that have yet to go on, and the texts that
 * are being interpreted. The kernel stack is full of old addresses that mean
 * nothing, so there we only look for machine code to return to. */
static bool search_task(const struct task *t, const uint8_t *stack)
{
    /* Machine code of the user may have moved to a stack of its own. */
    if (stack < t->stack_guard || stack >= t->stack_top)
        return false;
    for (; stack + sizeof(uint64_t) <= t->stack_top; stack++)
        check_code_address(*(const any_u64 *)stack);

    search_cells(t->sp, t->stack_base);
    search_cells(t->rp, t->return_base);
    check_address((uint64_t)t->ip, false);
    check_address((uint64_t)t->source.text, false);
    check_address((uint64_t)t->error_place, false);
    check_address((uint64_t)t->word, false);
    return true;
}

/* Everything that is in use for certain. Returns false if we do not know. */
static bool search_lasting(void)
{
    if (!search_task(task, __builtin_frame_address(0)))
        return false;
    for (const struct task *t = task->next; t != task; t = t->next)
        if (!search_task(t, (const uint8_t *)t->kernel_sp))
            return false;

    for (struct wordlist *l = NULL; (l = next_wordlist(l));) {
        if (!is_inside(l, &root_list))
            continue;
        search(l->start, l->here);
        for (const struct word *w = l->latest; w; w = w->previous)
            search_code(w);
    }
    return true;
}

static void search_found(void)
{
    while (found) {
        found = false;
        for (struct wordlist *l = root_list.next_sibling; l;
             l = l->next_sibling)
            for (struct word *w = l->latest; w; w = w->previous) {
                if ((w->flags & (IN_USE | SEARCHED)) != IN_USE)
                    continue;
                w->flags |= SEARCHED;
                /* Not the links to other words, which are not uses. */
                check_address((uint64_t)w->does, false);
                search((const uint8_t *)w->body,
                       (const uint8_t *)word_start(w) + word_size(w));
                search_code(w);
            }
    }
}

/* Frees the pages of a list on which there is nothing in use. */
static void free_pages_of(struct wordlist *list)
{
    uint64_t used[4] = { 0 };

    used[0] = list->latest ? 1 : 0;     /* struct wordlist itself */
    for (const struct word *w = list->latest; w; w = w->previous) {
        uint64_t first = (word_start(w) - (uint64_t)list) / PAGE_SIZE;
        uint64_t last = (word_start(w) + word_size(w) - 1 - (uint64_t)list) /
                        PAGE_SIZE;
        for (uint64_t i = first; i <= last; i++)
            used[i / 64] |= 1ull << i % 64;
    }

    /* The first page last, because it says which ones are free already. */
    for (int i = WORDLIST_PAGES - 1; i >= 0; i--) {
        uint64_t bit = 1ull << i % 64;

        if ((used[i / 64] | list->freed[i / 64]) & bit)
            continue;
        list->freed[i / 64] |= bit;
        pages_free((uint8_t *)list + i * PAGE_SIZE, 1);
    }
}

void free_forgotten(void)
{
    lowest = UINT64_MAX;
    highest = 0;
    for (struct wordlist *l = root_list.next_sibling; l; l = l->next_sibling) {
        if ((uint64_t)l < lowest)
            lowest = (uint64_t)l;
        if ((uint64_t)l->end > highest)
            highest = (uint64_t)l->end;
    }
    if (!highest)
        return;

    found = false;
    if (!search_lasting())
        return;                 /* Keep everything for now. */
    search_found();

    struct wordlist **link = &root_list.next_sibling;
    while (*link) {
        struct wordlist *list = *link;

        struct word **word_link = &list->latest;
        while (*word_link) {
            struct word *w = *word_link;
            if (w->flags & IN_USE) {
                w->flags &= ~(IN_USE | SEARCHED);
                word_link = &w->previous;
            } else {
                *word_link = w->previous;
            }
        }
        free_code_blocks(list);
        if (list->latest)
            link = &list->next_sibling;
        else
            *link = list->next_sibling;
        free_pages_of(list);
    }
}

static struct wordlist *owner(const struct word *w)
{
    struct wordlist *l = NULL;

    while ((l = next_wordlist(l)) && (l == &root_list || !is_in(l, w)))
        ;
    return l;
}

/* Puts the words of a branch back in the list whose memory they are in, from
 * the last to the first. EXPORT may have put them anywhere. */
static void gather_words(struct wordlist *branch)
{
    struct word *all = NULL;

    for (struct wordlist *l = NULL; (l = next_wordlist(l));) {
        struct word **link = &l->latest;
        while (*link) {
            struct word *w = *link;
            struct wordlist *home = owner(w);
            if (home && is_inside(home, branch)) {
                *link = w->previous;
                w->previous = all;
                all = w;
            } else {
                link = &w->previous;
            }
        }
    }
    while (all) {
        struct word *w = all;
        all = w->previous;

        struct word **link = &owner(w)->latest;
        while (*link > w)
            link = &(*link)->previous;
        w->previous = *link;
        *link = w;
    }
}

/* Takes a branch out of the tree and makes its lists siblings of the root. */
static void detach(struct wordlist *list)
{
    for (struct wordlist *l = list->first_child, *next; l; l = next) {
        next = l->next_sibling;
        detach(l);
    }

    uint64_t end = (uint64_t)list->here;
    for (struct word *w = list->latest; w; w = w->previous) {
        w->flags |= (end - word_start(w)) << SIZE_SHIFT;
        end = word_start(w);
    }

    catch_replace_wordlist(list, &root_list);
    if (main_task.line_wordlist == list)    /* The only one with a prompt */
        main_task.line_wordlist = &root_list;
    list->name->body[0] = 0;    /* Definitions may still have this word. */
    list->name = NULL;
    list->parent = list->first_child = NULL;
    list->next_sibling = root_list.next_sibling;
    root_list.next_sibling = list;
}

/* FORGET ( "name" -- ) */
WORD(w_forget)
{
    struct word *entry = parse_word();

    check_not_defining();
    if (entry->code != run_wordlist)
        fail_name(entry->name, entry->length, "is not a wordlist");
    struct wordlist *branch = (struct wordlist *)entry->body[0];
    if (is_inside(task->current_list, branch))
        fail_name(entry->name, entry->length, "is in use; leave it first");
    for (const struct task *t = task->next; t != task; t = t->next) {
        if (is_inside(t->current_list, branch))
            fail_name(entry->name, entry->length, "is in use by another task");
        /* Taking words out of lists could change the one before it. */
        if (t->defining)
            fail("another task is defining a word");
    }

    unlink_word(entry);
    entry->previous = NULL;     /* It still is in memory that is searched. */
    gather_words(branch);
    struct wordlist **link = &branch->parent->first_child;
    while (*link != branch)
        link = &(*link)->next_sibling;
    *link = branch->next_sibling;
    detach(branch);
    free_forgotten();
    task->definition_changes++;
}
