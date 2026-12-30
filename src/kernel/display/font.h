#ifndef FONT_H
#define FONT_H

#include <stdint.h>

/* For each printable ASCII character, eight rows, top first. Bit 0 is the leftmost pixel.
 * kernel/drivers/graphics.fs uses them, too. */
extern const uint8_t font_glyphs[95][8];

/* Characters outside printable ASCII are shown as '?'. */
const uint8_t *font_glyph(char c);

#endif
