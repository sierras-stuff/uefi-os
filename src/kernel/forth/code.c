/* Words in machine code. The assembler, in assembler/, makes the code, and this
 * puts it in memory.
 *
 * The code goes in an area of its own, because memory is never both writable and
 * executable. Wordlists get the area in blocks, when they need it. */
#include <string.h>

#include "cpu/cpu.h"
#include "forth/internal.h"
#include "memory/memory.h"
#include "memory/paging.h"

enum {
    CODE_BLOCKS = 16,
    CODE_BLOCK_PAGES = 16,
    CODE_PAGES = CODE_AREA_PAGES,
    CODE_ALIGNMENT = 16,
    /* Where code begins in a block. FORGET looks for addresses at every byte of the
     * data. At the start of a block, they could be as round as $180000, which is
     * also what it finds two bytes before a cell with the number $18. */
    CODE_START = 0x5d0,
    LONGEST_CODE = 16384,       /* MAX-CODE in common/assembler/code.fs */
};
static const uint8_t trap[] = { 0x0f, 0x0b };       /* ud2 */
enum { CODE_EXTRA = sizeof(trap) + CODE_ALIGNMENT };

_Static_assert(CODE_PAGES == CODE_BLOCKS * CODE_BLOCK_PAGES, "layout");

uint8_t *code_area;
static struct wordlist *block_owner[CODE_BLOCKS];

void code_init(void)
{
    code_area = require_pages(CODE_PAGES);
    set_executable(code_area, CODE_PAGES, true);
    cpu_set_stoppable_code(code_area, CODE_PAGES * PAGE_SIZE,
                           &stop_running);
}

/* Makes sure that the longest code fits, because the assembler has to know from
 * the start where the code will be. */
static void find_code_room(void)
{
    struct wordlist *list = task->current_list;
    bool enough = list->code_end - list->code_here >= LONGEST_CODE + CODE_EXTRA;

    if (user_mode) {
        /* The area belongs to the kernel, so a process gets blocks of its own, even if the kernel's list has room. */
        if (enough && (ucell)(list->code_end - code_area) > CODE_PAGES * PAGE_SIZE)
            return;
        push(CODE_BLOCK_PAGES);
        execute(&word_w_code_pages);
        uint8_t *block = (uint8_t *)pop();
        if (!block)
            fail("there is no room for more machine code");
        list->code_here = block;
        list->code_end = block + CODE_BLOCK_PAGES * PAGE_SIZE;
        return;
    }
    if (enough)
        return;
    for (int i = 0; i < CODE_BLOCKS; i++) {
        if (block_owner[i])
            continue;
        block_owner[i] = list;
        uint8_t *block = code_area + i * CODE_BLOCK_PAGES * PAGE_SIZE;
        list->code_here = block + CODE_START;
        list->code_end = block + CODE_BLOCK_PAGES * PAGE_SIZE;
        return;
    }
    fail("there is no room for more machine code");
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
    wait_for_code();     /* The assembler has only one buffer. */
    find_code_room();
    begin_definition(run_user);
    task->assembler = (struct word *)pop();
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

/* FINISH-CODE ( address length -- ) */
WORD(w_finish_code)
{
    static uint8_t copy[LONGEST_CODE + sizeof(trap)];
    struct wordlist *list = task->current_list;
    cell length = pop();
    const void *code = (const void *)pop();

    if (!task->assembler)
        fail("there is no code to end");
    /* As an unsigned number, a negative length is too long as well. START-CODE made sure that
     * there is room for the longest code. */
    if ((ucell)length > LONGEST_CODE)
        fail("there is no room for more machine code");

    uint8_t *to = list->code_here;
    comma((cell)to);
    /* The address of the code may be wrong, and the system recovers from that only while interrupts
     * are on. So this copies twice. */
    memcpy(copy, code, length);
    /* This catches code that does not return. */
    memcpy(copy + length, trap, sizeof(trap));
    push((cell)copy);
    push((cell)to);
    push(length + sizeof(trap));
    execute(&word_w_put_code);

    to += length + sizeof(trap);
    list->code_here = to + -(ucell)to % CODE_ALIGNMENT;
    list->latest->flags |= IS_CODE;
    end_definition(length);
}
