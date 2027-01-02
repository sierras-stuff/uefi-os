#ifndef CPU_H
#define CPU_H

#include <stdbool.h>
#include <stdint.h>

/* Stack contents built by the CPU and the stubs in entry.asm. */
struct interrupt_frame {
    uint64_t r15, r14, r13, r12, r11, r10, r9, r8;
    uint64_t rbp, rdi, rsi, rdx, rcx, rbx, rax;
    uint64_t vector, error;
    uint64_t rip, cs, rflags, rsp, ss;
};

#define MSR_GS_BASE 0xc0000101

enum { RECOVERY_STACK_SIZE = 16 * 1024 };

/* Installs the kernel's own segment and interrupt tables. */
void cpu_init(void);

/* Other processors need segments and stacks for interrupts of their own. The first function
 * allocates them, or returns NULL. The second is for the processor that they belong to. */
struct cpu_tables;
struct cpu_tables *cpu_tables_new(void);
uint64_t cpu_tables_pages(void);
void cpu_use_tables(struct cpu_tables *tables);

/* Fills them in again, before a processor that was reset can use them. */
void cpu_reset_tables(struct cpu_tables *tables);

/* Where another processor goes on after an exception, or after int VECTOR_CALL. The function gets
 * the argument and what happened, with interrupts off, on an empty stack. It must not return.
 * The address is that of a page fault, or for VECTOR_CALL what was in rdi. VECTOR_WAKE means that *stop
 * was set during machine code of the user. */
void cpu_set_recovery(struct cpu_tables *tables,
                      void (*function)(void *argument, uint64_t vector, uint64_t address),
                      void *argument, void *stack_top, const volatile bool *stop);

/* Other processors have this in fs, where the first one never does. interpreter.asm looks at it. */
enum { OTHER_PROCESSOR_MARK = 0x2b };
/* Sets fs, and in gs the address that is the argument of cpu_set_recovery(). */
void cpu_mark_other(void);

/* Whether this is another processor, or a helper of a process */
static inline bool on_other_processor(void)
{
    uint32_t mark;

    __asm__ volatile("mov %%fs, %0" : "=r"(mark));
    return mark == OTHER_PROCESSOR_MARK;
}

_Noreturn void cpu_halt(void);

/* entry.asm. Empties the kernel stack and calls a function that must not
 * return. */
_Noreturn void restart_stack(void (*function)(void));

/* entry.asm. Stores the stack pointer in *old and goes on with a stack that was
 * left in the same way. */
void switch_stack(uint64_t **old, uint64_t *new);

/* Says which page is below the kernel stack in use, to tell a stack overflow
 * from other page faults. */
void cpu_set_stack_guard(const void *page);

const char *cpu_exception_name(uint64_t vector);

struct fault {
    const char *name;
    bool is_page_fault;
    uint64_t address;           /* What a page fault was trying to access. */
};

/* Sets a function to recover from the next CPU exception, instead of halting.
 * It must not return. It runs on a stack of its own, so what is on the kernel
 * stack survives. It is used only once, so that a fault during recovery halts,
 * and only for faults that happen while interrupts are on, which excludes
 * interrupt handlers. */
void cpu_set_fault_handler(void (*handler)(const struct fault *));

/* Lets the fault handler also run when *stop is set while the CPU is in a range
 * of code. Such code can then be stopped without having to check for it. */
void cpu_set_stoppable_code(const void *start, uint64_t size,
                            const volatile bool *stop);

/* What ended a stay in user mode */
struct user_exit {
    uint64_t vector;            /* An exception, VECTOR_CALL, or an interrupt */
    uint64_t address;           /* For page faults */
};

/* Ports of devices */
struct port_range {
    uint16_t first, count;
};

/* Runs code in user mode, where the CPU refuses everything that could disturb the
 * kernel. It starts with the registers in the frame, and with the page tables of
 * space_new(). Returns when it calls the kernel, causes an exception, or has to stop
 * for the condition of cpu_set_stoppable_code(). With ONCE, and always on other processors, any
 * interrupt ends it. The frame then has its registers.
 *
 * It can use the ports in these ranges, and no others. MARK is the address that a helper of a
 * process gets in gs, with the mark of other processors in fs, or NULL. */
struct user_exit cpu_run_user_mode(struct interrupt_frame *frame, uint64_t *space,
                                   const struct port_range *ports, uint64_t port_count,
                                   const void *mark, bool once);

/* The stack on which fault handlers run. A process has one at the same address. */
extern uint8_t recovery_stack[RECOVERY_STACK_SIZE];

/* Interrupt vectors. The CPU reserves the first 32 for exceptions. */
enum {
    VECTOR_PROTECTION = 13,     /* also for what only the kernel may do */
    VECTOR_PAGE_FAULT = 14,
    VECTOR_TIMER = 32,
    VECTOR_IRQ = 33,            /* First of the ISA interrupts, 0 to 13. Must match drivers/. */
    VECTOR_SPURIOUS = 47,
    VECTOR_CALL = 48,           /* User mode calls the kernel: int 48 */
    VECTOR_WAKE = 49,           /* From another processor. Must match kernel/drivers/processors.fs. */
    VECTOR_COUNT = 50,
};

/* Handlers run with interrupts off. */
void cpu_set_interrupt_handler(unsigned vector, void (*handler)(unsigned vector));

static inline void interrupts_on(void)
{
    __asm__ volatile("sti" : : : "memory");
}

static inline void interrupts_off(void)
{
    __asm__ volatile("cli" : : : "memory");
}

/* Counts at a fixed speed, which system/usage.fs measures. */
static inline uint64_t cycles(void)
{
    uint32_t low, high;
    __asm__ volatile("rdtsc" : "=a"(low), "=d"(high));
    return (uint64_t)high << 32 | low;
}

/* Set by every interrupt of the first processor except exceptions. Whoever wants to sleep clears it before looking for
 * work, and does not sleep if it is set again by then. */
extern volatile bool interrupt_seen;

/* Turns interrupts on and sleeps until one arrives. The CPU guarantees that
 * none can slip in between the two instructions. */
static inline void wait_for_interrupt(void)
{
    __asm__ volatile("sti; hlt" : : : "memory");
}

static inline uint64_t read_msr(uint32_t msr)
{
    uint32_t low, high;
    __asm__ volatile("rdmsr" : "=a"(low), "=d"(high) : "c"(msr));
    return (uint64_t)high << 32 | low;
}

static inline void write_msr(uint32_t msr, uint64_t value)
{
    __asm__ volatile("wrmsr"
                     : : "c"(msr), "a"((uint32_t)value), "d"(value >> 32));
}

static inline void outb(uint16_t port, uint8_t value)
{
    __asm__ volatile("outb %0, %1" : : "a"(value), "Nd"(port));
}

static inline uint8_t inb(uint16_t port)
{
    uint8_t value;
    __asm__ volatile("inb %1, %0" : "=a"(value) : "Nd"(port));
    return value;
}

static inline uint32_t inl(uint16_t port)
{
    uint32_t value;
    __asm__ volatile("inl %1, %0" : "=a"(value) : "Nd"(port));
    return value;
}

#endif
