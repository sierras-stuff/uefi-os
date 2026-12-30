#include "display/transcript.h"

struct line {
    uint32_t length;
    char text[TRANSCRIPT_COLUMNS];
};

static struct line lines[TRANSCRIPT_LINES];
static uint64_t newest;         /* Counts up forever; wraps around in lines. */

static struct line *current(void)
{
    return &lines[newest % TRANSCRIPT_LINES];
}

static void next_line(void)
{
    newest++;
    current()->length = 0;
}

void transcript_put(char c)
{
    if (c == '\n') {
        next_line();
        return;
    }
    if (current()->length == TRANSCRIPT_COLUMNS)
        next_line();
    current()->text[current()->length++] = c;
}

void transcript_erase(void)
{
    if (current()->length)
        current()->length--;
}

void transcript_clear(void)
{
    newest = 0;
    current()->length = 0;
}

const char *transcript_line(uint64_t age, uint32_t *length)
{
    if (age > newest || age >= TRANSCRIPT_LINES) {
        *length = 0;
        return lines[0].text;
    }
    const struct line *line = &lines[(newest - age) % TRANSCRIPT_LINES];
    *length = line->length;
    return line->text;
}

uint64_t transcript_count(void)
{
    return newest < TRANSCRIPT_LINES ? newest + 1 : TRANSCRIPT_LINES;
}
