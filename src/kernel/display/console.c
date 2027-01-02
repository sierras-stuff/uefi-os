#include <stdarg.h>
#include <stdbool.h>
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "display/font.h"
#include "display/transcript.h"
#include "drivers/serial.h"

enum {
    SCALE = 2,
    CELL = 8 * SCALE,       /* Glyphs are square. */
    LINE_HEIGHT = CELL + 4,
    MAX_COLUMNS = 240,      /* Enough for a 3840x2160 display. */
    MAX_ROWS = 108,
};

#define FOREGROUND 0x00d8d8d8
#define BACKGROUND 0x00181818

static struct framebuffer fb;
static uint32_t columns, rows, column, row;
static bool capturing = true;   /* The graphical desktop comes first. */
static bool cursor_visible;

/* What is on screen. Scrolling compares against this instead of reading the
 * framebuffer, which is very slow on real hardware. */
static char cells[MAX_ROWS][MAX_COLUMNS];
/* Where the text of each row ended when the next row began, so that console_erase
 * finds the way back. */
static uint32_t ends[MAX_ROWS];

static void draw_cell(uint32_t r, uint32_t c, bool inverted)
{
    const uint8_t *glyph = font_glyph(cells[r][c]);

    uint32_t size = CELL * fb.scale, zoom = SCALE * fb.scale;

    for (uint32_t y = 0; y < size; y++) {
        volatile uint32_t *line =
            fb.pixels + (uint64_t)(r * LINE_HEIGHT * fb.scale + y) * fb.stride + c * size;
        for (uint32_t x = 0; x < size; x++)
            line[x] = (glyph[y / zoom] >> (x / zoom) & 1) != inverted
                          ? FOREGROUND : BACKGROUND;
    }
}

static void set_cell(uint32_t r, uint32_t c, char ch)
{
    if (cells[r][c] == ch)
        return;
    cells[r][c] = ch;
    draw_cell(r, c, false);
}

static void newline(void)
{
    ends[row] = column;
    column = 0;
    if (++row < rows)
        return;
    row = rows - 1;
    for (uint32_t r = 0; r < rows; r++)
        for (uint32_t c = 0; c < columns; c++)
            set_cell(r, c, r + 1 < rows ? cells[r + 1][c] : ' ');
    memmove(ends, ends + 1, (rows - 1) * sizeof(ends[0]));
}

/* Continues in the next row, and takes along the word that does not fit. A word as
 * long as the row, or with only blanks before it, is divided instead. */
static void wrap(void)
{
    uint32_t start = column, before, length;
    char word[MAX_COLUMNS];

    while (start > 0 && cells[row][start - 1] != ' ')
        start--;
    for (before = start; before > 0 && cells[row][before - 1] == ' ';)
        before--;
    if (!before)
        start = column;
    length = column - start;
    memcpy(word, cells[row] + start, length);
    for (uint32_t c = start; c < column; c++)
        set_cell(row, c, ' ');
    column = start;
    newline();
    while (column < length) {
        set_cell(row, column, word[column]);
        column++;
    }
}

static void screen_put(char c)
{
    if (!rows || !columns)
        return;
    if (c == '\n') {
        newline();
        return;
    }
    /* Blanks after the last column are counted, but nobody sees them. */
    if (column >= columns && c == ' ') {
        column++;
        return;
    }
    if (column > columns)
        newline();
    else if (column == columns)
        wrap();
    set_cell(row, column++, c);
}

static void draw_cursor(bool visible)
{
    if (!capturing && rows && column < columns)
        draw_cell(row, column, visible);
}

void console_put(char c)
{
    if (c == '\n')
        serial_put('\r');
    serial_put(c);
    if (capturing) {
        transcript_put(c);
        return;
    }
    /* A task can print while another one waits for input. */
    if (cursor_visible)
        draw_cursor(false);
    screen_put(c);
    if (cursor_visible)
        draw_cursor(true);
}

void console_capture(bool on)
{
    capturing = on;
}

void console_show_report(void)
{
    if (!capturing)
        return;
    capturing = false;
    console_clear();

    /* The lines before the report usually say what led to it. A computer without a serial
     * port shows them nowhere else. Half of the screen is left for the report. */
    uint64_t age = transcript_count() < rows / 2 ? transcript_count() : rows / 2;
    while (age--) {
        uint32_t length;
        const char *text = transcript_line(age, &length);
        for (uint32_t i = 0; i < length; i++)
            screen_put(text[i]);
        screen_put('\n');
    }
}

void console_erase(void)
{
    serial_put('\b');
    serial_put(' ');
    serial_put('\b');

    if (capturing) {
        transcript_erase();
        return;
    }
    if (column == 0 && row > 0)
        column = ends[--row];
    if (column > 0)
        column--;
    if (rows && column < columns)
        set_cell(row, column, ' ');
}

static void clear_screen(void)
{
    /* Every pixel, because programs can draw outside of the text. */
    for (uint32_t y = 0; y < fb.full_height; y++)
        for (uint32_t x = 0; x < fb.full_width; x++)
            fb.pixels[(uint64_t)y * fb.stride + x] = BACKGROUND;
    memset(cells, ' ', sizeof(cells));
    row = column = 0;
}

void console_clear(void)
{
    if (capturing) {
        transcript_clear();
        return;
    }
    if (!fb.pixels)
        return;
    clear_screen();
}

void console_show_cursor(bool visible)
{
    cursor_visible = visible;
    draw_cursor(visible);
}

void console_set_scale(uint32_t scale)
{
    if (!fb.pixels)
        return;
    fb.scale = scale;
    fb.width = fb.full_width / scale;
    fb.height = fb.full_height / scale;
    columns = fb.width / CELL < MAX_COLUMNS ? fb.width / CELL : MAX_COLUMNS;
    rows = fb.height / LINE_HEIGHT < MAX_ROWS ? fb.height / LINE_HEIGHT : MAX_ROWS;
    clear_screen();
}

void console_init(const struct framebuffer *framebuffer)
{
    serial_init();

    fb = *framebuffer;
    console_set_scale(fb.scale);
}

static void put_number(uint64_t value, bool negative, unsigned base,
                       int width, char pad)
{
    char digits[20];        /* 2^64 has 20 decimal digits. */
    int n = 0;

    do {
        digits[n++] = "0123456789abcdef"[value % base];
        value /= base;
    } while (value);

    if (negative && pad == '0')
        console_put('-');
    for (int i = n + negative; i < width; i++)
        console_put(pad);
    if (negative && pad != '0')
        console_put('-');
    while (n)
        console_put(digits[--n]);
}

void kprintf(const char *f, ...)
{
    va_list args;
    va_start(args, f);

    for (; *f; f++) {
        if (*f != '%') {
            console_put(*f);
            continue;
        }
        f++;

        char pad = ' ';
        int width = 0;
        bool is_long = false;

        if (*f == '0') {
            pad = '0';
            f++;
        }
        while (*f >= '0' && *f <= '9')
            width = width * 10 + *f++ - '0';
        while (*f == 'l') {
            is_long = true;
            f++;
        }

        switch (*f) {
        case 'c':
            console_put(va_arg(args, int));
            break;
        case 's':
            for (const char *s = va_arg(args, const char *); *s; s++)
                console_put(*s);
            break;
        case 'd': {
            int64_t v = is_long ? va_arg(args, int64_t) : va_arg(args, int);
            put_number(v < 0 ? -(uint64_t)v : (uint64_t)v, v < 0, 10, width,
                       pad);
            break;
        }
        case 'u':
        case 'x': {
            uint64_t v = is_long ? va_arg(args, uint64_t)
                                 : va_arg(args, unsigned);
            put_number(v, false, *f == 'x' ? 16 : 10, width, pad);
            break;
        }
        case 'p':
            console_put('0');
            console_put('x');
            put_number((uint64_t)va_arg(args, void *), false, 16, 0, ' ');
            break;
        case '%':
            console_put('%');
            break;
        case '\0':
            goto done;
        default:
            console_put('%');
            console_put(*f);
        }
    }
done:
    va_end(args);
}

void panic(const char *message)
{
    console_show_report();
    kprintf("\n*** Kernel panic: %s\nSystem halted.\n", message);
    cpu_halt();
}
