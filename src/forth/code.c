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
    CODE_PAGES = CODE_BLOCKS * CODE_BLOCK_PAGES,
    CODE_ALIGNMENT = 16,
    /* Where code begins in a block. FORGET looks for addresses at every byte of the
     * data. At the start of a block, they could be as round as $180000, which is
     * also what it finds two bytes before a cell with the number $18. */
    CODE_START = 0x5d0,
    LONGEST_CODE = 16384,       /* MAX-CODE in assembler/code.fs */
};
static const uint8_t trap[] = { 0x0f, 0x0b };       /* ud2 */
enum { CODE_EXTRA = sizeof(trap) + CODE_ALIGNMENT };

static uint8_t *code_area;
static struct wordlist *block_owner[CODE_BLOCKS];
static bool code_area_open;     /* Writable, so nothing in it can run. */

static void open_code_area(bool open)
{
    set_executable(code_area, CODE_PAGES, !open);
    code_area_open = open;
}

void close_code_area(void)
{
    if (code_area_open)
        open_code_area(false);
}

void code_init(void)
{
    code_area = require_pages(CODE_PAGES);
    open_code_area(false);
    cpu_set_stoppable_code(code_area, CODE_PAGES * PAGE_SIZE,
                           &stop_running);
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
        uint8_t *block = code_area + i * CODE_BLOCK_PAGES * PAGE_SIZE;
        list->code_here = block + CODE_START;
        list->code_end = block + CODE_BLOCK_PAGES * PAGE_SIZE;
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
