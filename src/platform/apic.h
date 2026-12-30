#ifndef APIC_H
#define APIC_H

#include <stdint.h>

/* Sets up the interrupt controllers and starts the timer. */
void apic_init(void);

/* The number of this CPU core, for the controllers that send it interrupts */
uint64_t apic_id(void);

/* Tells the controller that the current interrupt has been dealt with. */
void apic_end_interrupt(void);

/* Calls `handler` every millisecond, with interrupts off. */
void timer_connect(void (*handler)(void));

/* Milliseconds since the timer started. */
uint64_t uptime_ms(void);

void sleep_ms(uint64_t duration);

#endif
