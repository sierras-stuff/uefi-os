#include "display/transcript.h"

struct line {
    uint32_t length;
    bool continues;             /* in the next line, because it was too long */
    char text[TRANSCRIPT_COLUMNS];
};

static struct line lines[TRANSCRIPT_LINES];
static uint64_t newest;         /* Counts up forever; wraps around in lines. */
static uint64_t first;          /* after the last time that everything was cleared */

static struct line *current(void)
{
    return &lines[newest % TRANSCRIPT_LINES];
}

static void next_line(void)
{
    newest++;
    current()->length = 0;
    current()->continues = false;
}

void transcript_put(char c)
{
    if (c == '\n') {
        next_line();
        return;
    }
    if (current()->length == TRANSCRIPT_COLUMNS) {
        current()->continues = true;
        next_line();
    }
    current()->text[current()->length++] = c;
}

void transcript_erase(void)
{
    if (current()->length)
        current()->length--;
}

void transcript_clear(void)
{
    next_line();
    first = newest;
}

static bool exists(uint64_t age)
{
    return age < transcript_count();
}

const char *transcript_line(uint64_t age, uint32_t *length)
{
    if (!exists(age)) {
        *length = 0;
        return lines[0].text;
    }
    const struct line *line = &lines[(newest - age) % TRANSCRIPT_LINES];
    *length = line->length;
    return line->text;
}

bool transcript_continues(uint64_t age)
{
    return exists(age) && lines[(newest - age) % TRANSCRIPT_LINES].continues;
}

uint64_t transcript_newest(void)
{
    return newest;
}

uint64_t transcript_count(void)
{
    uint64_t count = newest - first + 1;
    return count < TRANSCRIPT_LINES ? count : TRANSCRIPT_LINES;
}
