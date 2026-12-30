#ifndef CONSOLE_H
#define CONSOLE_H

#include "boot.h"

/* Text output, sent to both the screen and the first serial port. */
void console_init(const struct framebuffer *fb);

/* Supports %c %s %d %u %x %p %%, the l modifier, and zero or space padding
 * to a width (such as %016lx). */
void kprintf(const char *format, ...) __attribute__((format(printf, 1, 2)));

/* Reports an error the kernel cannot recover from, and halts. */
_Noreturn void panic(const char *message);

#endif
