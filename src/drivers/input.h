#ifndef INPUT_H
#define INPUT_H

#include <stdbool.h>

/* Typed characters, from the keyboard and the serial port alike. Enter is
 * '\n' and Backspace is '\b'. */

#define CONTROL(letter) ((letter) & 0x1f)
enum { CONTROL_C = CONTROL('C') };

/* Set when Ctrl-C is typed. Whoever acts on it clears it. */
extern volatile bool input_interrupted;

/* Called by drivers, with interrupts off. */
void input_put(char c);
bool input_full(void);

bool input_ready(void);

/* Waits for a character. Returns CONTROL_C at once, without clearing it, while
 * input_interrupted is set. */
char input_get(void);

#endif
