/* Text: reading source text and the numbers in it. numbers.fs writes numbers. */
#include <string.h>

#include "display/console.h"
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
    ucell radix = current_task()->base, result = 0;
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

/* ---- Output */

void print(const char *text, cell length)
{
    for (cell i = 0; i < length; i++)
        console_put(text[i]);
}
