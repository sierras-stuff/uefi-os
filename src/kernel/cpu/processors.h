#ifndef PROCESSORS_H
#define PROCESSORS_H

#include <stdbool.h>
#include <stdint.h>

struct processor;
struct task;
struct word;

/* Puts the code with which processors start in the first MiB. Returns its page, or 0 if
 * there is none that they can use. */
uint64_t processors_prepare(void);

/* The page is no longer needed. */
void processors_finish(void);

/* Offsets are repeated in kernel/drivers/processors.fs. The first processor sets work to start, and
 * the other one sets it to NULL when it is done. */
struct processor {
    void *stack_top;            /* processors.asm expects it here. */
    volatile bool running;
    struct cpu_tables *tables;
    struct word *volatile work; /* The word that it runs now */
    void *volatile sp;          /* of the data stack, before and after the work */
    const char *volatile error; /* What went wrong, or NULL */
    volatile uint64_t address;  /* For page faults, and a word that it cannot run */
    struct word *word;          /* Only for processors.fs: the last work, or 0 */
    void *data_top;             /* Where the data stack is empty */
    void *return_top;
    uint64_t id;                /* for apic_send() */
    volatile int64_t error_length;
    volatile int64_t thrown;    /* If the error is a number for THROW */
    struct processor *self;     /* gs only gives the contents of an address. */
    struct task *task;          /* What its words use as their task: the visitor, or one that is only for this */
    struct task *volatile visitor;      /* A task that runs here now (task.c), or NULL */
    volatile bool recall;       /* The visitor has to go back before its next word, */
    volatile bool stop;         /* also from the middle of machine code of the user. */
    volatile uint64_t since;    /* When the visitor came, in milliseconds */
    struct processor *next;
    volatile uint64_t busy;     /* How long it has had something to do, in cycles, */
    volatile uint64_t busy_since;       /* and since when it has that now, or 0 */
};

/* Allocates what a processor needs for itself, or returns NULL. */
struct processor *processor_new(void);

/* Has to be called before it starts, also when it starts again. */
void processor_reset(struct processor *processor);

/* All that have memory */
extern struct processor *first_other;

/* For a visitor on another processor: goes on with it on the first one, and returns there. Returns false
 * if the caller is no task. */
bool go_home(void);

/* Which of these the next one to start gets */
extern struct processor *starting_processor;

/* Ends the work of the processor that calls this, with a text that has to stay where it is, or with
 * a number for THROW. */
_Noreturn void processor_fail(const char *message, int64_t length, int64_t code);

/* Notes what has ended the work, for whoever wants the results. */
void processor_note_error(struct processor *processor, uint64_t vector, uint64_t address);

/* interpreter.asm. Runs a word with these stacks, and returns the first one as it is afterwards. */
void *execute_elsewhere(struct word *word, void *sp, void *rp);

/* A helper is to a process what another processor is to the kernel: it runs words, has stacks but no
 * task, and uses the same memory. This allocates the memory for one, or returns NULL. */
struct processor *helper_new(uint64_t *space);
/* Where its stack for machine code begins, whatever the process has written there */
uint64_t helper_stack_top(const struct processor *helper);

/* Any processor can call this after a change that the first one may be waiting for. */
void processors_wake_first(void);

#endif
