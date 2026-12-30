#ifndef PROCESSORS_H
#define PROCESSORS_H

#include <stdint.h>

struct processor;
struct word;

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

/* Ends the work of the processor that calls this, with a text that has to stay where it is, or with
 * a number for THROW. */
_Noreturn void processor_fail(const char *message, int64_t length, int64_t code);

/* What they all work on together. processors.fs sets these. */
extern struct word *volatile shared_word;
extern volatile uint64_t shared_requests;

#endif
