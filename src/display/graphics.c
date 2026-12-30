#include <stddef.h>

#include "display/font.h"
#include "display/graphics.h"
#include "drivers/mouse.h"
#include "memory/memory.h"

static struct framebuffer screen;
static uint32_t *canvas;        /* screen.width pixels per row */
static uint32_t *shown;         /* What graphics_show last put on screen. */
static bool use_canvas, show_all;

/* '#' is the outline and '.' the inside. */
static const char *const pointer[] = {
    "#",
    "##",
    "#.#",
    "#..#",
    "#...#",
    "#....#",
    "#.....#",
    "#......#",
    "#.......#",
    "#........#",
    "#.........#",
    "#......#####",
    "#...#..#",
    "#..# #..#",
    "#.#  #..#",
    "##    #..#",
    "#     #..#",
    "       ##",
};
enum { POINTER_WIDTH = 12, POINTER_HEIGHT = 18 };

void graphics_init(const struct framebuffer *fb)
{
    screen = *fb;
}

bool graphics_use_canvas(bool use)
{
    if (use && !canvas) {
        uint64_t size = (uint64_t)screen.width * screen.height * 4;
        uint64_t pages = (size + PAGE_SIZE - 1) / PAGE_SIZE;

        if (!screen.pixels)
            return false;
        uint32_t *memory = pages_alloc(2 * pages);
        if (!memory)
            return false;
        canvas = memory;
        shown = memory + pages * PAGE_SIZE / 4;
    }
    use_canvas = use;
    show_all = true;            /* Text may have changed the screen. */
    return true;
}

bool graphics_canvas_in_use(void)
{
    return use_canvas;
}

/* Puts a colour in the order that the screen uses. */
static uint32_t to_pixel(uint32_t colour)
{
    if (!screen.red_first)
        return colour;
    return (colour & 0xff) << 16 | (colour & 0xff00) | (colour >> 16 & 0xff);
}

/* Two pixels at an address, which may be that of any pixel */
typedef uint64_t __attribute__((aligned(4), may_alias)) two_pixels;

static void fill_line(uint32_t *line, uint32_t pixel, int64_t width)
{
    uint64_t two = (uint64_t)pixel << 32 | pixel;
    int64_t i = 0;

    for (; i + 1 < width; i += 2)
        *(two_pixels *)(line + i) = two;
    if (i < width)
        line[i] = pixel;
}

static void fill(uint32_t pixel, int64_t x, int64_t y,
                 int64_t width, int64_t height)
{
    int64_t screen_width = screen.width, screen_height = screen.height;

    if (!screen.pixels || x >= screen_width || y >= screen_height ||
        width <= 0 || height <= 0)
        return;
    if (x < 0) {
        width += x;
        x = 0;
    }
    if (y < 0) {
        height += y;
        y = 0;
    }
    if (width > screen_width - x)
        width = screen_width - x;
    if (height > screen_height - y)
        height = screen_height - y;

    for (int64_t row = y; row < y + height; row++) {
        if (use_canvas) {
            fill_line(canvas + row * screen.width + x, pixel, width);
        } else {
            volatile uint32_t *line = screen.pixels + row * screen.stride + x;
            for (int64_t i = 0; i < width; i++)
                line[i] = pixel;
        }
    }
}

void graphics_box(uint32_t colour, int64_t x, int64_t y,
                  int64_t width, int64_t height)
{
    fill(to_pixel(colour), x, y, width, height);
}

void graphics_text(const char *text, int64_t length, uint32_t colour,
                   int64_t x, int64_t y)
{
    enum { SCALE = GRAPHICS_CHAR_SIZE / 8 };
    uint32_t pixel = to_pixel(colour);

    for (; length > 0 && x < screen.width;
         length--, text++, x += GRAPHICS_CHAR_SIZE) {
        const uint8_t *glyph = font_glyph(*text);
        for (int row = 0; row < 8; row++)
            for (int column = 0; column < 8; column++)
                if (glyph[row] >> column & 1)
                    fill(pixel, x + column * SCALE, y + row * SCALE,
                         SCALE, SCALE);
    }
}

/* Puts the mouse pointer on the canvas and keeps what was there in `under`, or
 * puts that back. */
static void pointer_on_canvas(bool on, const struct mouse *mouse,
                              uint32_t under[POINTER_HEIGHT][POINTER_WIDTH])
{
    for (uint32_t y = 0; y < POINTER_HEIGHT; y++) {
        for (uint32_t x = 0; pointer[y][x]; x++) {
            uint32_t to_x = mouse->x + x, to_y = mouse->y + y;

            if (to_x >= screen.width || to_y >= screen.height)
                continue;
            uint32_t *at = canvas + (uint64_t)to_y * screen.width + to_x;
            if (!on) {
                *at = under[y][x];
                continue;
            }
            under[y][x] = *at;
            if (pointer[y][x] != ' ')
                *at = pointer[y][x] == '#' ? 0x000000 : 0xffffff;
        }
    }
}

enum { BLOCK = 8 };             /* pixels that are compared at once */

static bool same_block(const uint32_t *a, const uint32_t *b)
{
    const two_pixels *x = (const two_pixels *)a, *y = (const two_pixels *)b;

    return !((x[0] ^ y[0]) | (x[1] ^ y[1]) | (x[2] ^ y[2]) | (x[3] ^ y[3]));
}

static void show_pixels(const uint32_t *from, uint32_t *old, volatile uint32_t *to,
                        uint32_t count, bool all)
{
    for (uint32_t i = 0; i < count; i++) {
        uint32_t pixel = from[i];

        if (all || old[i] != pixel)
            to[i] = old[i] = pixel;
    }
}

void graphics_show(void)
{
    uint32_t under[POINTER_HEIGHT][POINTER_WIDTH];

    if (!use_canvas)
        return;

    struct mouse mouse;
    mouse_state(&mouse);
    pointer_on_canvas(true, &mouse, under);

    /* Screen memory is slow, so write only the pixels that changed. Usually these are
     * few, so what takes the time is finding them. */
    for (uint32_t y = 0; y < screen.height; y++) {
        const uint32_t *from = canvas + (uint64_t)y * screen.width;
        uint32_t *old = shown + (uint64_t)y * screen.width;
        volatile uint32_t *to = screen.pixels + (uint64_t)y * screen.stride;
        uint32_t x = 0;

        if (!show_all)
            for (; x + BLOCK <= screen.width; x += BLOCK)
                if (!same_block(old + x, from + x))
                    show_pixels(from + x, old + x, to + x, BLOCK, false);
        show_pixels(from + x, old + x, to + x, screen.width - x, show_all);
    }
    show_all = false;

    pointer_on_canvas(false, &mouse, under);
}
