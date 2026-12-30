/* Text: reading source text and typed lines, and converting numbers. */
#include <string.h>

#include "display/console.h"
#include "drivers/input.h"
#include "forth/internal.h"

/* ---- Source text */

static bool at_end(const struct source_text *from)
{
    return (ucell)from->position >= (ucell)from->length;
}

/* Returns the text up to a delimiter, and moves past the delimiter. */
const char *parse(char delimiter, cell *length)
{
    struct source_text *from = &task->source;
    const char *start = from->text + from->position;

    *length = 0;
    while (!at_end(from) && from->text[from->position] != delimiter) {
        from->position++;
        ++*length;
    }
    if (!at_end(from))
        from->position++;
    return start;
}

static bool is_space(char c)
{
    return (unsigned char)c <= ' ';
}

/* Returns the next word of the text. The length is 0 at the end. */
const char *parse_name(cell *length)
{
    struct source_text *from = &task->source;

    while (!at_end(from) && is_space(from->text[from->position]))
        from->position++;

    const char *start = from->text + from->position;
    *length = 0;
    while (!at_end(from) && !is_space(from->text[from->position])) {
        from->position++;
        ++*length;
    }
    if (!at_end(from))
        from->position++;
    return start;
}

struct word *parse_word(void)
{
    cell length;
    const char *name = parse_name(&length);

    if (!length)
        fail("a name is missing");
    struct word *w = find(name, length);
    if (!w)
        fail_name(name, length, "is not defined");
    return w;
}

/* S" gives a text, or compiles code that will. */
WORD(w_s_quote)
{
    cell length;
    const char *text = parse('"', &length);

    if (task->compiling) {
        comma((cell)&word_string_run);
        comma(length);
        char *copy = (char *)task->current_list->here;
        allot(length);
        memcpy(copy, text, length);
        align_here();
    } else {
        push((cell)text);
        push(length);
    }
}

/* ---- Numbers */

static char lower(char c)
{
    return c >= 'A' && c <= 'Z' ? c + 32 : c;
}

bool parse_number(const char *s, cell length, cell *value)
{
    ucell radix = task->base, result = 0;
    bool negative = false;

    if (length == 3 && s[0] == '\'' && s[2] == '\'') {
        *value = s[1];
        return true;
    }
    if (length && (*s == '$' || *s == '#' || *s == '%')) {
        radix = *s == '$' ? 16 : *s == '#' ? 10 : 2;
        s++, length--;
    } else if (length > 2 && s[0] == '0' && lower(s[1]) == 'x' &&
               radix < 34) {    /* otherwise X is a digit */
        radix = 16;
        s += 2, length -= 2;
    }
    if (length && *s == '-') {
        negative = true;
        s++, length--;
    }
    if (!length)
        return false;

    for (; length; s++, length--) {
        char c = lower(*s);
        ucell digit = c >= '0' && c <= '9' ? c - '0'
                    : c >= 'a' && c <= 'z' ? c - 'a' + 10 : 99;
        if (digit >= radix)
            return false;
        result = result * radix + digit;
    }
    *value = negative ? -result : result;
    return true;
}

/* Writes a number to the end of a buffer and returns where it starts. */
static char *format_number(char *buffer, ucell value, bool negative)
{
    char *at = buffer + NUMBER_SIZE;

    if (task->base < 2 || task->base > 36) {
        task->base = 10;
        fail("BASE must be from 2 to 36; it is now 10");
    }
    if (negative)
        value = -value;
    do {
        *--at = "0123456789abcdefghijklmnopqrstuvwxyz"[value % task->base];
        value /= task->base;
    } while (value);
    if (negative)
        *--at = '-';
    return at;
}

void print_number(ucell value, bool negative, cell width)
{
    char buffer[NUMBER_SIZE];
    char *start = format_number(buffer, value, negative);
    cell length = buffer + NUMBER_SIZE - start;

    for (; width > length; width--)
        console_put(' ');
    print(start, length);
}

WORD(w_number_to_text)
{
    cell a = pop();
    char *start = format_number(task->number, a, a < 0);

    push((cell)start);
    push(task->number + NUMBER_SIZE - start);
}

WORD(w_dot_s)
{
    kprintf("<%ld> ", (long)(task->stack_base - task->sp));
    for (cell *at = task->stack_base; at-- > task->sp;) {
        print_number(*at, *at < 0, 0);
        console_put(' ');
    }
}

/* ---- Input and output */

void print(const char *text, cell length)
{
    for (cell i = 0; i < length; i++)
        console_put(text[i]);
}

/* Keys that the task with the interface has passed on */
enum { PASSED_SIZE = 256 };     /* A power of two */
static char passed[PASSED_SIZE];
static unsigned passed_head, passed_tail;   /* Count up forever. */

bool key_available(void)
{
    bool any_passed = passed_head != passed_tail;

    /* Keys that cannot be passed on have to wait, or they would be lost. */
    if (task == ui_task)
        return input_ready() && passed_head - passed_tail < PASSED_SIZE;
    return task == key_task && (any_passed || (!ui_task && input_ready()));
}

static char take_key(void)
{
    if (task != ui_task && passed_head != passed_tail)
        return passed[passed_tail++ % PASSED_SIZE];
    return input_take();
}

/* PASS-KEY ( char -- ) */
WORD(w_pass_key)
{
    char c = pop();

    if (passed_head - passed_tail < PASSED_SIZE)
        passed[passed_head++ % PASSED_SIZE] = c;
}

/* PASSED-KEY ( -- char | 0 ) takes back one that nobody has read. */
WORD(w_passed_key)
{
    push(passed_head != passed_tail ? passed[passed_tail++ % PASSED_SIZE] : 0);
}

/* Lets others run until there is a key, or until this task has to stop. If there
 * is a key, a Ctrl-C for another task is no reason to wait: under ALONE, that
 * task could not react to it. */
static void wait_for_key(void)
{
    while (!key_available() && !stop_running &&
           !(input_interrupted && task == &main_task))
        wait_turn();
}

/* KEY ( -- char ) */
WORD(w_key)
{
    wait_for_key();
    check_interrupted();
    push(take_key());
}

cell read_line(char *line, cell size)
{
    cell length = 0;

    for (;;) {
        console_show_cursor(true);
        wait_for_key();
        console_show_cursor(false);
        check_interrupted();
        char c = take_key();

        if (c == '\n') {
            console_put(' ');
            return length;
        }
        if (c == '\b') {
            if (length) {
                length--;
                console_erase();
            }
        } else if (c == '\t' || (c >= ' ' && c <= '~')) {
            if (c == '\t')
                c = ' ';
            if (length < size) {
                line[length++] = c;
                console_put(c);
            }
        }
    }
}

/* ACCEPT ( address size -- length ) */
WORD(w_accept)
{
    cell size = pop();

    push(read_line((char *)pop(), size));
}
