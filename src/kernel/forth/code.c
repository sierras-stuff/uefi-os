/* Words in machine code. The assembler, in libraries/assembler/, makes the code, and this
 * puts it in memory.
 *
 * The code goes in an area of its own, because memory is never both writable and
 * executable. Wordlists get pages of it when they need them. */
#include <string.h>

#include "cpu/cpu.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum {
    CODE_PAGES = CODE_AREA_PAGES,
    CODE_ALIGNMENT = 16,
    /* Where code begins in the first page that a list gets. FORGET looks for addresses at every byte of the
     * data. At the start of a page, they could be as round as $180000, which is
     * also what it finds two bytes before a cell with the number $18. */
    CODE_START = 0x1d0,
    PROCESS_PAGES = 16,         /* A process asks for at least so many. */
};
static const uint8_t trap[] = { 0x0f, 0x0b };       /* ud2 */

uint8_t *code_area;
static struct page_use {
    struct wordlist *owner;
    bool continued;             /* The page before this one belongs to the same code. */
} page_use[CODE_PAGES];

void code_init(void)
{
    code_area = require_pages(CODE_PAGES);
    set_executable(code_area, CODE_PAGES, true);
    cpu_set_stoppable_code(code_area, CODE_PAGES * PAGE_SIZE,
                           &stop_running);
}

/* Returns the first of so many free pages in a row, or -1. */
static cell find_free_pages(cell count)
{
    cell run = 0;

    for (cell i = 0; i < CODE_PAGES; i++) {
        run = page_use[i].owner ? 0 : run + 1;
        if (run == count)
            return i - count + 1;
    }
    return -1;
}

/* Makes sure that the current list has room for so many bytes of code. */
static void find_code_room(ucell length)
{
    struct wordlist *list = task->current_list;
    ucell needed = length + sizeof(trap), size = CODE_PAGES * PAGE_SIZE;

    if (length > size)
        fail("there is no room for more machine code");
    /* The area belongs to the kernel, so a process gets pages of its own, even if the kernel's list has room. */
    if ((ucell)(list->code_end - list->code_here) >= needed &&
        !(user_mode && (ucell)(list->code_end - code_area) <= size))
        return;

    cell pages = (needed + CODE_START + PAGE_SIZE - 1) / PAGE_SIZE;
    uint8_t *start;
    if (user_mode) {
        pages = pages < PROCESS_PAGES ? PROCESS_PAGES : pages;
        push(pages);
        execute(&word_w_code_pages);
        start = (uint8_t *)pop();
        if (!start)
            fail("there is no room for more machine code");
    } else {
        cell first = find_free_pages(pages);

        if (first < 0)
            fail("there is no room for more machine code");
        for (cell i = 0; i < pages; i++)
            page_use[first + i] = (struct page_use){ list, i > 0 };
        start = code_area + first * PAGE_SIZE;
    }
    list->code_here = start + CODE_START;
    list->code_end = start + pages * PAGE_SIZE;
}

/* Whether a word of the list has its code between these places */
static bool has_code(const struct wordlist *list, const uint8_t *start, const uint8_t *end)
{
    for (const struct word *w = list->latest; w; w = w->previous)
        if (w->code == run_user && w->body[0] >= (cell)start && w->body[0] < (cell)end)
            return true;
    return false;
}

void free_code_pages(struct wordlist *list)
{
    for (cell i = 0, next; i < CODE_PAGES; i = next) {
        uint8_t *start = code_area + i * PAGE_SIZE, *end;

        for (next = i + 1; next < CODE_PAGES && page_use[next].continued; next++)
            ;
        end = code_area + next * PAGE_SIZE;
        if (page_use[i].owner != list || has_code(list, start, end))
            continue;
        memset(page_use + i, 0, (next - i) * sizeof(*page_use));
        if (list->code_end == end)
            list->code_here = list->code_end = NULL;
    }
}

/* START-CODE ( xt "name" -- ) begins a word in machine code. Until FINISH-CODE,
 * the given word gets to read the source. */
WORD(w_start_code)
{
    check_not_defining();
    wait_for_code();     /* The assembler has only one buffer. */
    begin_definition(run_user);
    task->assembler = (struct word *)pop();
}

/* CODE-ROOM ( length -- address ) returns where code of this length will be. */
WORD(w_code_room)
{
    find_code_room(pop());
    push((cell)task->current_list->code_here);
}

/* (MORE-PAGES) ( n -- address | 0 ) is a service for a process. */
WORD(w_more_pages)
{
    push((cell)pages_alloc(pop()));
}

/* (CODE-PAGES) ( n -- address | 0 ) is a service. */
WORD(w_code_pages)
{
    fail("only a process needs pages for its code");
}

/* (PUT-CODE) ( from to length -- ) copies code to where it can run. A process has this as a service. */
WORD(w_put_code)
{
    cell length = pop();
    void *to = (void *)pop();
    const void *from = (const void *)pop();

    /* Nothing in the area can run while it is writable, and that includes the words that run in
     * interrupts. */
    interrupts_off();
    set_executable(code_area, CODE_PAGES, false);
    memcpy(to, from, length);
    set_executable(code_area, CODE_PAGES, true);
    interrupts_on();
}

static void put_code(const void *from, uint8_t *to, cell length)
{
    push((cell)from);
    push((cell)to);
    push(length);
    execute(&word_w_put_code);
}

/* FINISH-CODE ( address length -- ) */
WORD(w_finish_code)
{
    struct wordlist *list = task->current_list;
    cell length = pop();
    const volatile uint8_t *code = (const volatile uint8_t *)pop();

    if (!task->assembler)
        fail("there is no code to end");
    /* As an unsigned number, a negative length is too long as well. */
    find_code_room(length);

    uint8_t *to = list->code_here;
    comma((cell)to);
    /* The address of the code may be wrong, and the system recovers from that only while interrupts
     * are on. So this looks at every page first. */
    for (cell i = 0; i < length; i += PAGE_SIZE)
        (void)code[i];
    if (length)
        (void)code[length - 1];
    put_code((const void *)code, to, length);
    /* This catches code that does not return. */
    put_code(trap, to + length, sizeof(trap));

    to += length + sizeof(trap);
    to += -(ucell)to % CODE_ALIGNMENT;
    list->code_here = to < list->code_end ? to : list->code_end;
    list->latest->flags |= IS_CODE;
    end_definition(length);
}
