#ifndef MOUSE_H
#define MOUSE_H

#include <stdint.h>

struct mouse {
    int32_t x, y;               /* Always on the screen. */
    uint32_t buttons;           /* Bit 0 left, bit 1 right, bit 2 middle. */
};

/* Keeps the pointer within a screen of this size, starting in the middle. */
void mouse_init(uint32_t width, uint32_t height);

struct mouse mouse_state(void);

/* Called by the PS/2 driver, with interrupts off. */
void mouse_receive(uint8_t byte);

#endif
