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
    ORDER_PAGE = PAGE_SIZE / sizeof(struct wordlist *),     /* Lists in a page */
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

void note_system_words(void)
{
    for (struct wordlist *l = NULL; (l = next_wordlist(l));)
        l->system_end = l->here;
}

bool is_from_user(const void *address)
{
    const uint8_t *a = address;

    for (struct wordlist *l = NULL; (l = next_wordlist(l));)
        if (a >= l->start && a < l->end)
            return a >= l->system_end;
    return false;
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

/* Makes room for so many lists. In a process, the pages come from a service, so the task has to have the
 * registers of Forth when this is called. */
static bool make_order_room(struct search_order *order, cell count)
{
    cell pages = 1;

    if (count <= order->room)
        return true;
    while (pages * ORDER_PAGE < count)
        pages *= 2;
    struct wordlist **lists;
    if (user_mode) {
        push(pages);
        execute(&word_w_more_pages);
        lists = (struct wordlist **)pop();
    } else {
        lists = pages_alloc(pages);
    }
    if (!lists)
        return false;
    memcpy(lists, order->lists, order->count * sizeof(*lists));
    free_order(order);
    order->lists = lists;
    order->room = pages * ORDER_PAGE;
    return true;
}

/* Those of a process end with it. */
void free_order(struct search_order *order)
{
    if (order->room >= ORDER_PAGE && !user_mode)
        pages_free(order->lists, order->room / ORDER_PAGE);
}

bool copy_order(struct search_order *to, const struct search_order *from)
{
    if (!make_order_room(to, from->count))
        return false;
    memcpy(to->lists, from->lists, from->count * sizeof(*to->lists));
    to->count = from->count;
    return true;
}

void restore_order(const struct search_order *order)
{
    /* It was the order of this task before, so there is room. */
    memcpy(task->order.lists, order->lists, order->count * sizeof(*order->lists));
    task->order.count = order->count;
    task->current_list = task->order.lists[0];
}

void enter_wordlist(struct wordlist *list)
{
    struct search_order *order = &task->order;
    cell i = 0;

    check_not_defining();
    if (list == task->current_list)
        return;
    if (!is_inside_existing(list))
        fail("this wordlist has been forgotten");
    if (list == &root_list) {
        order->count = 1;
    } else {
        while (i < order->count && order->lists[i] != list)
            i++;
        if (i == order->count) {
            if (!make_order_room(order, i + 1))
                fail("there is not enough memory for another wordlist");
            order->count++;
        }
        memmove(order->lists + 1, order->lists, i * sizeof(*order->lists));
    }
    order->lists[0] = list;
    task->current_list = list;
    task->definition_changes++; /* The program needs this line, too. */
}

/* ENTER-WORDLIST ( wordlist -- ) */
WORD(w_enter_wordlist) { enter_wordlist((struct wordlist *)pop()); }

struct wordlist *available_to(const struct task *t, cell n)
{
    return n >= 0 && n < t->order.count ? t->order.lists[n] : NULL;
}

struct wordlist *nth_available(cell n)
{
    return available_to(task, n);
}

void remember_line_order(void)
{
    if (!copy_order(&line_order, &task->order))
        fail("there is not enough memory");
}

void restore_line_order(void)
{
    if (line_order.count)
        restore_order(&line_order);
}

void drop_from_order(struct search_order *order, const struct wordlist *list)
{
    cell i = 0;

    while (i < order->count && order->lists[i] != list)
        i++;
    if (i == order->count)
        return;
    order->count--;
    memmove(order->lists + i, order->lists + i + 1, (order->count - i) * sizeof(*order->lists));
}

static void drop_from_task(struct task *t, const struct wordlist *list)
{
    drop_from_order(&t->order, list);
    t->current_list = t->order.lists[0];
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
