#ifndef KEYBOARD_H
#define KEYBOARD_H

/* Starts the PS/2 keyboard, which passes what is typed to input_put. Does
 * nothing if there is no keyboard controller. */
void keyboard_init(void);

#endif
