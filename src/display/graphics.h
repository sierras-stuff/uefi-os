#ifndef GRAPHICS_H
#define GRAPHICS_H

#include <stdbool.h>
#include <stdint.h>

#include "boot/boot.h"

/* Drawing in pixels. Colours are 0xrrggbb. Whatever falls outside the screen is
 * left out. */

void graphics_init(const struct framebuffer *fb);

/* Chooses where to draw: straight to the screen, or to a canvas in memory that
 * graphics_show copies there, which avoids flicker. Returns false if there is
 * no screen or not enough memory for a canvas. */
bool graphics_use_canvas(bool use);
bool graphics_canvas_in_use(void);

/* Shows the canvas, with the mouse pointer on top. */
void graphics_show(void);

void graphics_box(uint32_t colour, int64_t x, int64_t y,
                  int64_t width, int64_t height);

/* Characters are GRAPHICS_CHAR_SIZE pixels wide and high. */
enum { GRAPHICS_CHAR_SIZE = 16 };
void graphics_text(const char *text, int64_t length, uint32_t colour,
                   int64_t x, int64_t y);

#endif
