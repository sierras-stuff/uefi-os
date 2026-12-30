/* The dictionary is a tree of wordlists. Each has memory for its words and their
 * data, which only grows until the list is forgotten. Here is what is needed before
 * wordlists.fs, or while another list is entered. */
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

static bool is_inside(const struct wordlist *list, const struct wordlist *branch)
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

void wordlists_init(void)
{
    root_list.start = root_list.here = require_pages(DICTIONARY_PAGES);
    root_list.end = root_list.start + DICTIONARY_PAGES * PAGE_SIZE;
    root_list.latest = last_built_in;

    root_list.name = create("forth", 5, run_wordlist);
    comma((cell)&root_list);
}
