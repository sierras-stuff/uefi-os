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

void graphics_box(uint32_t colour, int64_t x, int64_t y,
                  int64_t width, int64_t height)
{
    int64_t screen_width = screen.width, screen_height = screen.height;

    if (!screen.pixels || x >= screen_width || y >= screen_height)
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

    if (screen.red_first)
        colour = (colour & 0xff) << 16 | (colour & 0xff00) |
                 (colour >> 16 & 0xff);

    for (int64_t row = y; row < y + height; row++) {
        if (use_canvas) {
            uint32_t *line = canvas + row * screen.width + x;
            for (int64_t i = 0; i < width; i++)
                line[i] = colour;
        } else {
            volatile uint32_t *line = screen.pixels + row * screen.stride + x;
            for (int64_t i = 0; i < width; i++)
                line[i] = colour;
        }
    }
}

void graphics_text(const char *text, int64_t length, uint32_t colour,
                   int64_t x, int64_t y)
{
    enum { SCALE = GRAPHICS_CHAR_SIZE / 8 };

    for (; length > 0; length--, text++, x += GRAPHICS_CHAR_SIZE) {
        const uint8_t *glyph = font_glyph(*text);
        for (int row = 0; row < 8; row++)
            for (int column = 0; column < 8; column++)
                if (glyph[row] >> column & 1)
                    graphics_box(colour, x + column * SCALE, y + row * SCALE,
                                 SCALE, SCALE);
    }
}

void graphics_show(void)
{
    uint32_t under[POINTER_HEIGHT][POINTER_WIDTH];
    struct mouse mouse = mouse_state();

    if (!use_canvas)
        return;

    /* Put the pointer on the canvas for a moment. */
    for (int32_t y = 0; y < POINTER_HEIGHT; y++) {
        for (int32_t x = 0; pointer[y][x]; x++) {
            uint32_t *at = canvas + (uint64_t)(mouse.y + y) * screen.width +
                           mouse.x + x;
            if (mouse.x + x >= (int32_t)screen.width ||
                mouse.y + y >= (int32_t)screen.height)
                continue;
            under[y][x] = *at;
            if (pointer[y][x] != ' ')
                *at = pointer[y][x] == '#' ? 0x000000 : 0xffffff;
        }
    }

    /* Screen memory is slow, so write only the pixels that changed. */
    for (uint32_t y = 0; y < screen.height; y++) {
        const uint32_t *from = canvas + (uint64_t)y * screen.width;
        uint32_t *old = shown + (uint64_t)y * screen.width;
        volatile uint32_t *to = screen.pixels + (uint64_t)y * screen.stride;
        for (uint32_t x = 0; x < screen.width; x++)
            if (show_all || old[x] != from[x])
                to[x] = old[x] = from[x];
    }
    show_all = false;

    for (int32_t y = 0; y < POINTER_HEIGHT; y++)
        for (int32_t x = 0; pointer[y][x]; x++)
            if (mouse.x + x < (int32_t)screen.width &&
                mouse.y + y < (int32_t)screen.height)
                canvas[(uint64_t)(mouse.y + y) * screen.width + mouse.x + x] =
                    under[y][x];
}
