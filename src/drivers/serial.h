#ifndef SERIAL_H
#define SERIAL_H

/* Driver for the first serial port. Does nothing if there is none. */
void serial_init(void);

/* Starts passing received characters to input_put. */
void serial_start_input(void);

void serial_put(char c);

/* Passes on waiting characters, for as long as there is room for them. Call
 * with interrupts off. */
void serial_receive(void);

#endif
