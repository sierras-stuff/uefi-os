#ifndef FONT_H
#define FONT_H

#include <stdint.h>

/* Eight rows, top first. Bit 0 is the leftmost pixel. Characters outside
 * printable ASCII are shown as '?'. */
const uint8_t *font_glyph(char c);

#endif
