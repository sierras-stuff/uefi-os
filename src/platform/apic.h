#ifndef APIC_H
#define APIC_H

#include <stdbool.h>
#include <stdint.h>

#include "memory/memory.h"

/* Sets up the interrupt controllers and starts the timer. */
void apic_init(void);

/* The same for another processor, which only needs to receive requests. */
void apic_init_other(void);

/* The number of this processor, for the controllers that send it interrupts */
uint64_t apic_id(void);

/* Sends a request to another processor. The meaning of its bits is that of the interrupt
 * command register. Returns false if no request can reach a processor of that number. */
bool apic_send(uint64_t id, uint64_t request);

/* Tells the controller that the current interrupt has been dealt with. */
void apic_end_interrupt(void);

/* Calls `handler` every millisecond, with interrupts off. */
void timer_connect(void (*handler)(void));

/* Milliseconds since the timer started. */
uint64_t uptime_ms(void);
struct clock_page {
    volatile uint64_t milliseconds;
    uint8_t unused[PAGE_SIZE - sizeof(uint64_t)];
};
extern struct clock_page clock_page;

void sleep_ms(uint64_t duration);

#endif
