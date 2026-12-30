#ifndef KEYBOARD_H
#define KEYBOARD_H

#include <stdint.h>

/* Called by the PS/2 driver with each byte from the keyboard. Passes typed
 * characters to input_put. */
void keyboard_receive(uint8_t code);

#endif
