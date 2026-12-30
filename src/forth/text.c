/* Text: reading source text and typed lines, and converting numbers. */
#include <string.h>

#include "display/console.h"
#include "drivers/input.h"
#include "forth/internal.h"

const char *source;
cell source_length, source_position;
cell base = 10;

/* ---- Source text */

static bool at_end(void)
{
    return (ucell)source_position >= (ucell)source_length;
}

/* Returns the text up to a delimiter, and moves past the delimiter. */
const char *parse(char delimiter, cell *length)
{
    const char *start = source + source_position;

    *length = 0;
    while (!at_end() && source[source_position] != delimiter) {
        source_position++;
        ++*length;
    }
    if (!at_end())
        source_position++;
    return start;
}

static bool is_space(char c)
{
    return (unsigned char)c <= ' ';
}

/* Returns the next word of the text. The length is 0 at the end. */
const char *parse_name(cell *length)
{
    while (!at_end() && is_space(source[source_position]))
        source_position++;

    const char *start = source + source_position;
    *length = 0;
    while (!at_end() && !is_space(source[source_position])) {
        source_position++;
        ++*length;
    }
    if (!at_end())
        source_position++;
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

    if (compiling) {
        comma((cell)&word_string_run);
        comma(length);
        char *copy = (char *)current_list->here;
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
    ucell radix = base, result = 0;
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
enum { NUMBER_SIZE = 65 };      /* 64 digits in base 2, and a sign */
static char *format_number(char *buffer, ucell value, bool negative)
{
    char *at = buffer + NUMBER_SIZE;

    if (base < 2 || base > 36) {
        base = 10;
        fail("BASE must be from 2 to 36; it is now 10");
    }
    if (negative)
        value = -value;
    do {
        *--at = "0123456789abcdefghijklmnopqrstuvwxyz"[value % base];
        value /= base;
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
    static char buffer[NUMBER_SIZE];
    cell a = pop();
    char *start = format_number(buffer, a, a < 0);

    push((cell)start);
    push(buffer + NUMBER_SIZE - start);
}

WORD(w_dot_s)
{
    kprintf("<%ld> ", (long)(stack_base - sp));
    for (cell *at = stack_base; at-- > sp;) {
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

char read_key(void)
{
    char c = input_get();

    check_interrupted();
    return c;
}

cell read_line(char *line, cell size)
{
    cell length = 0;

    for (;;) {
        console_show_cursor(true);
        char c = input_get();
        console_show_cursor(false);
        check_interrupted();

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
