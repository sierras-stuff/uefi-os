/* Named values: "{ width height | area -- }" at the start of a definition takes two
 * numbers from the stack and makes room for a third one, which is 0 at first. A name gives
 * its value, and TO and +TO change it.
 *
 * The values are on the return stack. r15 points to the r15 of the caller there, and
 * below that are the values, the first one at the highest address. So leaving the
 * definition takes one step, whatever has been put on that stack since, such as DO loops.
 *
 * The names stay in the definition, after a cell with how many there are. Here they are
 * looked up while it is compiled, and SEE shows them later. */
#include <string.h>

#include "forth/internal.h"

enum { MAX_LOCALS = 16 };

/* words/compiling.asm and see/definitions.fs know this, too. */
struct locals {
    uint8_t taken, others;      /* how many come from the stack, and how many do not */
    uint16_t length;            /* of the names */
    uint32_t size;              /* the same, up to the next cell of the definition */
    char names[];
};
_Static_assert(sizeof(struct locals) == sizeof(cell), "layout");

static void add_name(struct locals *locals, const char *name, cell length)
{
    char *place = locals->names + locals->length;

    allot(length + 1);
    memcpy(place, name, length);
    place[length] = ' ';
    locals->length += length + 1;
}

/* { ( "names" -- ) */
WORD(w_locals)
{
    cell length;
    bool taken = true, comment = false;

    if (task->locals)
        fail("this definition already has names");
    if (task->sp != task->sp_before)
        fail("names have to come before IF, DO, BEGIN or similar, or after its end");
    comma((cell)&word_locals_run);
    struct locals *locals = (struct locals *)task->current_list->here;
    comma(0);
    for (;;) {
        const char *name = parse_name(&length);

        if (!length)
            fail("} is missing after the names");
        if (same_text(name, length, "}", 1))
            break;
        if (same_text(name, length, "--", 2))
            comment = true;     /* What it returns is only for the reader. */
        if (comment)
            continue;
        if (same_text(name, length, "|", 1))
            taken = false;
        else if (locals->taken + locals->others == MAX_LOCALS || length > 255)
            fail("too many names, or a name that is too long");
        else if (taken)
            locals->taken++;
        else
            locals->others++;
        add_name(locals, name, length);
    }
    align_here();
    locals->size = task->current_list->here - (uint8_t *)locals->names;
    task->locals = locals;
}

/* Returns where the value is, in bytes from r15, or 0 if there is none of that name. */
cell find_local(const char *name, cell length)
{
    const struct locals *locals = task->locals;
    cell place = 0;

    if (!locals)
        return 0;
    for (const char *at = locals->names, *end = at + locals->length; at < end; at++) {
        const char *start = at;

        while (*at != ' ')
            at++;
        if (at - start == 1 && *start == '|')
            continue;
        place -= sizeof(cell);
        if (same_text(start, at - start, name, length))
            return place;
    }
    return 0;
}

/* FIND-LOCAL ( name length -- place | 0 ) */
WORD(w_find_local)
{
    cell length = pop();

    push(find_local((const char *)pop(), length));
}

/* Adds a word to a definition. EXIT also has to forget the values. ALONE puts on the
 * return stack what has to run at the end, and that must not be forgotten with them. */
void compile_word(struct word *w)
{
    if (task->locals && (w == &word_alone || w == &word_undisturbed))
        fail_name(w->name, w->length, "has to come before the names");
    comma((cell)(w == &word_exit && task->locals ? &word_exit_locals : w));
}

/* DOES> ends the definition as EXIT does. What follows can have names of its own. */
WORD(w_does)
{
    if (task->locals)
        comma((cell)&word_drop_locals);
    task->locals = NULL;
    comma((cell)&word_does_run);
}
