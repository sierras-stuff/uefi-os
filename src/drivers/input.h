#ifndef INPUT_H
#define INPUT_H

#include <stdbool.h>
#include <stdint.h>

/* Typed characters, from the keyboard and the serial port alike. Enter is
 * '\n' and Backspace is '\b'. */

#define CONTROL(letter) ((letter) & 0x1f)
enum { CONTROL_C = CONTROL('C') };

/* Added to the character of an arrow or another editing key if Shift is held. */
enum { SHIFTED = 0x80 };

/* Set when Ctrl-C is typed. The code that acts on it clears it. */
extern volatile bool input_interrupted;

/* While this is not 0, Ctrl-C is a character like others, so that the editor can
 * copy with it. It still interrupts if no task reads it. */
extern volatile int64_t input_takes_control_c;

/* Called by drivers, with interrupts off. */
void input_put(char c);
bool input_full(void);

bool input_ready(void);

/* Returns the next character. Call only if input_ready(). */
char input_take(void);

#endif
