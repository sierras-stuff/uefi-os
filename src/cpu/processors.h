#ifndef PROCESSORS_H
#define PROCESSORS_H

#include <stdint.h>

struct processor;

/* Puts the code with which processors start in the first MiB. Returns its page, or 0 if
 * there is none that they can use. */
uint64_t processors_prepare(void);

/* The page is no longer needed. */
void processors_finish(void);

/* Allocates what a processor needs for itself, or returns NULL. */
struct processor *processor_new(void);

/* Has to be called before it starts, also when it starts again. */
void processor_reset(struct processor *processor);

/* Which of these the next one to start gets */
extern struct processor *starting_processor;

/* What they all work on together. processors.fs sets these. */
extern void *volatile shared_code;
extern volatile uint64_t shared_requests;

#endif
