#ifndef SERIAL_H
#define SERIAL_H

#include <stdbool.h>

/* The first serial port, to which all text output goes. kernel/drivers/serial.fs receives from it. */
void serial_init(void);
extern bool serial_present;

/* Does nothing if there is no port. */
void serial_put(char c);

#endif
