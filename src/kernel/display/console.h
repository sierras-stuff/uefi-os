#ifndef CONSOLE_H
#define CONSOLE_H

#include <stdbool.h>

#include "boot/boot.h"

/* Text output, sent to both the screen and the first serial port. */
void console_init(const struct framebuffer *fb);

/* Changes how much everything is enlarged, and clears the screen. */
void console_set_scale(uint32_t scale);

/* While capturing, output goes to the transcript instead of the screen. The
 * serial port still gets a copy. */
void console_capture(bool on);

/* Clears the screen for the report of a problem that stops the kernel, unless
 * it shows text already. */
void console_show_report(void);

void console_put(char c);

/* Removes the last character. */
void console_erase(void);

void console_clear(void);

/* Shows or hides a block at the current position. */
void console_show_cursor(bool visible);

/* Supports %c %s %d %u %x %p %%, the l modifier, and zero or space padding
 * to a width (such as %016lx). */
void kprintf(const char *format, ...) __attribute__((format(printf, 1, 2)));

/* Reports an error the kernel cannot recover from, and halts. */
_Noreturn void panic(const char *message);

#endif
