/* The dictionary is a tree of wordlists. Each has memory for its words and their
 * data, which only grows until the list is forgotten.
 *
 * Each task has a search order: the lists in which it looks for names. Naming a list puts it
 * first, and new words go there. The outermost list always comes last. It has the words about
 * wordlists, and its name is ONLY, because entering it leaves nothing else.
 *
 * Here is what is needed before wordlists.fs, or while another list is entered. */
#include <string.h>

#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum {
    FORTH_PAGES = 4096,         /* Memory for the words of FORTH */
    ROOT_PAGES = 256,           /* As many as LIST-PAGES in wordlists.fs */
    OTHERS = ORDER_SIZE - 1,
};

struct wordlist root_list, forth_list;

/* Of the first task, when its line began */
static struct search_order line_order;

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
    struct wordlist **others = task->other_lists;
    int i = 0;

    check_not_defining();
    if (list == task->current_list)
        return;
    if (!is_inside_existing(list))
        fail("this wordlist has been forgotten");
    if (list == &root_list) {
        others[0] = NULL;
    } else {
        while (others[i] && others[i] != list)
            i++;
        if (!others[i]) {
            if (i + 1 == OTHERS)
                fail("too many wordlists are available; begin again with only");
            others[i + 1] = NULL;
        }
        memmove(others + 1, others, i * sizeof(*others));
        others[0] = task->current_list;
    }
    task->current_list = list;
    task->definition_changes++; /* The program needs this line, too. */
}

struct wordlist *available_to(const struct task *t, cell n)
{
    if (n == 0)
        return t->current_list;
    return n > 0 && n <= OTHERS ? t->other_lists[n - 1] : NULL;
}

struct wordlist *nth_available(cell n)
{
    return available_to(task, n);
}

void get_order(const struct task *t, struct search_order *order)
{
    order->lists[0] = t->current_list;
    memcpy(order->lists + 1, t->other_lists, sizeof(t->other_lists));
}

void set_order(struct task *t, const struct search_order *order)
{
    t->current_list = order->lists[0];
    memcpy(t->other_lists, order->lists + 1, sizeof(t->other_lists));
}

void remember_line_order(void)
{
    get_order(task, &line_order);
}

void restore_line_order(void)
{
    if (line_order.lists[0])
        set_order(task, &line_order);
}

void drop_from_order(struct search_order *order, const struct wordlist *list)
{
    int i = 0;

    while (i < ORDER_SIZE && order->lists[i] && order->lists[i] != list)
        i++;
    for (; i < ORDER_SIZE && order->lists[i]; i++)
        order->lists[i] = i + 1 < ORDER_SIZE ? order->lists[i + 1] : NULL;
}

static void drop_from_task(struct task *t, const struct wordlist *list)
{
    struct search_order order;

    get_order(t, &order);
    drop_from_order(&order, list);
    set_order(t, &order);
}

void drop_wordlist(const struct wordlist *list)
{
    struct task *t = task;

    do
        drop_from_task(t, list);
    while ((t = t->next) != task);
    drop_from_order(&line_order, list);
    drop_from_catchers(list);
}

/* Takes the current list out of the search order, and goes on in the one around it. */
void end_wordlist(void)
{
    struct wordlist *list = task->current_list;

    check_not_defining();
    if (list == &root_list || list == &forth_list)
        fail("this is the outermost wordlist");
    drop_from_task(task, list);
    task->definition_changes++;
    if (list->parent != &root_list)     /* That would leave no others. */
        enter_wordlist(list->parent);
}

static void set_memory(struct wordlist *list, cell pages)
{
    list->start = list->here = require_pages(pages);
    list->end = list->start + pages * PAGE_SIZE;
}

static void name_wordlist(struct wordlist *list, const char *name)
{
    list->name = create(name, strlen(name), run_wordlist);
    list->name->flags |= FIRST_ONLY;
    comma((cell)list);
}

void wordlists_init(void)
{
    set_memory(&root_list, ROOT_PAGES);
    set_memory(&forth_list, FORTH_PAGES);
    forth_list.latest = last_built_in;
    forth_list.parent = &root_list;
    root_list.first_child = &forth_list;

    name_wordlist(&root_list, "only");
    name_wordlist(&forth_list, "forth");
    enter_wordlist(&forth_list);
}
