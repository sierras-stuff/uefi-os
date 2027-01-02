#include <stddef.h>
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "memory/memory.h"
#include "platform/apic.h"

enum { CODE_SELECTOR = 0x08, DATA_SELECTOR = 0x10, TSS_SELECTOR = 0x18 };
/* The 3 means user mode. */
enum { USER_DATA_SELECTOR = 0x28 | 3, USER_CODE_SELECTOR = 0x30 | 3 };
enum {
    VECTOR_NMI = 2,
    VECTOR_BREAKPOINT = 3,
    VECTOR_DOUBLE_FAULT = 8,
    VECTOR_MACHINE_CHECK = 18,
};
enum { FAULT_FETCH = 1 << 4 };    /* In the error code of a page fault */
enum { FLAG_ALWAYS_SET = 1 << 1, FLAG_INTERRUPTS = 1 << 9 };
/* The flags that programs may change: the results of arithmetic, and the direction */
enum { USER_FLAGS = 0xcd5 };

/* For data that the CPU needs while the page tables of user mode are in use */
#define CPU_BSS  __attribute__((section(".bss.cpu")))

struct table_register {
    uint16_t limit;
    uint64_t base;
} __attribute__((packed));

struct tss {
    uint32_t reserved0;
    uint64_t rsp[3];
    uint64_t reserved1;
    uint64_t ist[7];
    uint64_t reserved2;
    uint16_t reserved3;
    uint16_t iomap_base;
} __attribute__((packed));

struct idt_entry {
    uint16_t offset_low;
    uint16_t selector;
    uint8_t ist;
    uint8_t type;
    uint16_t offset_mid;
    uint32_t offset_high;
    uint32_t reserved;
};

/* entry.asm */
extern const uint8_t stack_guard[];
extern const uint64_t interrupt_stubs[VECTOR_COUNT];
void load_gdt(const void *descriptor, uint16_t code, uint16_t data,
              uint16_t tss);
uint64_t interrupt_dispatch(struct interrupt_frame *frame);
void enter_user_mode(struct interrupt_frame *frame, uint64_t tables, uint64_t *kernel_sp);
void leave_user_mode(void);
#define ENTRY_DATA extern __attribute__((visibility("hidden")))
ENTRY_DATA uint64_t kernel_tables;   /* The same for all processors */

static void (*handlers[VECTOR_COUNT])(unsigned vector);
static void (*fault_handler)(const struct fault *);
static const uint8_t *current_guard = stack_guard;
static struct {
    uint64_t start, size;
    const volatile bool *stop;
} stoppable;
static CPU_BSS struct idt_entry idt[256];

/* Handlers do not run on the kernel stack, because that may be nearly full.
 * An exception can happen in an interrupt handler, and a serious problem in
 * either, so each of these has a stack of its own. */
enum { STACK_SERIOUS = 1, STACK_EXCEPTION, STACK_INTERRUPT, STACK_COUNT };

static const uint64_t segments[] = {
    0,
    0x00af9b000000ffff,     /* 64-bit kernel code */
    0x00cf93000000ffff,     /* kernel data */
    0, 0,                   /* TSS, filled in by cpu_reset_tables */
    0x00cff3000000ffff,     /* data for user mode */
    0x00affb000000ffff,     /* 64-bit code for user mode */
};

/* What each processor has for itself. They share the IDT. */
struct cpu_tables {
    uint8_t stacks[STACK_COUNT - 1][16 * 1024] __attribute__((aligned(16)));
    uint64_t gdt[sizeof(segments) / sizeof(segments[0])];
    struct tss tss;
    /* A bit for each port, which is 0 if user mode may use it. The CPU reads two bytes at a time, so
     * there has to be one more. It expects all of this right behind the TSS. */
    uint8_t closed_ports[65536 / 8 + 1];
    /* For user mode */
    struct interrupt_frame user_frame;
    struct user_exit user_exit;
    uint64_t user_tables, kernel_sp;
    bool leave_always;          /* Every interrupt ends the stay in user mode. */
    /* Only for other processors, see cpu_set_recovery */
    void (*recovery)(void *argument, uint64_t vector, uint64_t address);
    void *recovery_argument, *recovery_stack;
    const volatile bool *stop;
};
_Static_assert(offsetof(struct cpu_tables, closed_ports) ==
               offsetof(struct cpu_tables, tss) + sizeof(struct tss), "layout");
static CPU_BSS struct cpu_tables first_tables;

uint8_t recovery_stack[RECOVERY_STACK_SIZE] __attribute__((aligned(16)));

void cpu_reset_tables(struct cpu_tables *t)
{
    uint64_t base = (uint64_t)&t->tss;
    uint64_t limit = sizeof(t->tss) + sizeof(t->closed_ports) - 1;

    memset(&t->tss, 0, sizeof(t->tss));
    for (int i = 0; i < STACK_COUNT - 1; i++)
        t->tss.ist[i] = (uint64_t)(t->stacks[i] + sizeof(t->stacks[i]));
    t->tss.iomap_base = sizeof(t->tss);
    memset(t->closed_ports, 0xff, sizeof(t->closed_ports));

    memcpy(t->gdt, segments, sizeof(segments));
    t->gdt[3] = limit | (base & 0xffffff) << 16 | 0x89ull << 40 |
                (base >> 24 & 0xff) << 56;
    t->gdt[4] = base >> 32;
}

uint64_t cpu_tables_pages(void)
{
    return (sizeof(struct cpu_tables) + PAGE_SIZE - 1) / PAGE_SIZE;
}

struct cpu_tables *cpu_tables_new(void)
{
    struct cpu_tables *new = pages_alloc(cpu_tables_pages());

    if (new)
        cpu_reset_tables(new);
    return new;
}

void cpu_use_tables(struct cpu_tables *t)
{
    struct table_register gdtr = { sizeof(t->gdt) - 1, (uint64_t)t->gdt };
    struct table_register idtr = { sizeof(idt) - 1, (uint64_t)idt };

    load_gdt(&gdtr, CODE_SELECTOR, DATA_SELECTOR, TSS_SELECTOR);
    __asm__ volatile("lidt %0" : : "m"(idtr));
}

void cpu_set_recovery(struct cpu_tables *t,
                      void (*function)(void *argument, uint64_t vector, uint64_t address),
                      void *argument, void *stack_top, const volatile bool *stop)
{
    t->recovery = function;
    t->recovery_argument = argument;
    t->recovery_stack = stack_top;
    t->stop = stop;
}

/* Those of the processor that this runs on */
static struct cpu_tables *current_tables(void)
{
    struct table_register gdtr;

    __asm__ volatile("sgdt %0" : "=m"(gdtr));
    return (struct cpu_tables *)(gdtr.base - offsetof(struct cpu_tables, gdt));
}

/* Programs in user mode can change these two registers. */
static void load_marks(const struct cpu_tables *t)
{
    if (t == &first_tables) {
        __asm__ volatile("mov %0, %%fs" : : "r"(DATA_SELECTOR));
        return;
    }
    __asm__ volatile("mov %0, %%fs" : : "r"(OTHER_PROCESSOR_MARK));
    write_msr(MSR_GS_BASE, (uint64_t)t->recovery_argument);
}

void cpu_mark_other(void)
{
    load_marks(current_tables());
}

static int stack_for(int vector)
{
    if (vector == VECTOR_NMI || vector == VECTOR_DOUBLE_FAULT ||
        vector == VECTOR_MACHINE_CHECK)
        return STACK_SERIOUS;
    return vector < VECTOR_TIMER ? STACK_EXCEPTION : STACK_INTERRUPT;
}

static void idt_init(void)
{
    for (int i = 0; i < VECTOR_COUNT; i++) {
        uint64_t stub = interrupt_stubs[i];
        idt[i] = (struct idt_entry){
            .offset_low = stub,
            .offset_mid = stub >> 16,
            .offset_high = stub >> 32,
            .selector = CODE_SELECTOR,
            .ist = stack_for(i),
            /* An interrupt gate. Only one can be used by programs in user mode. */
            .type = i == VECTOR_CALL ? 0xee : 0x8e,
        };
    }
}

void cpu_init(void)
{
    idt_init();
    cpu_reset_tables(&first_tables);
    cpu_use_tables(&first_tables);
}

void cpu_set_interrupt_handler(unsigned vector, void (*handler)(unsigned vector))
{
    handlers[vector] = handler;
}

void cpu_set_fault_handler(void (*handler)(const struct fault *))
{
    fault_handler = handler;
}

void cpu_set_stack_guard(const void *page)
{
    current_guard = page;
}

void cpu_set_stoppable_code(const void *start, uint64_t size,
                            const volatile bool *stop)
{
    stoppable.start = (uint64_t)start;
    stoppable.size = size;
    stoppable.stop = stop;
}

void cpu_halt(void)
{
    __asm__ volatile("sfence");     /* sends the last pixels of a report to the screen */
    for (;;)
        __asm__ volatile("cli; hlt");
}

const char *cpu_exception_name(uint64_t vector)
{
    static const char *const names[] = {
        "divide error", "debug", "non-maskable interrupt", "breakpoint",
        "overflow", "bound range exceeded", "invalid opcode",
        "device not available", "double fault", "coprocessor overrun",
        "invalid TSS", "segment not present", "stack fault",
        "general protection fault", "page fault", "reserved",
        "x87 floating point", "alignment check", "machine check",
        "SIMD floating point",
    };
    return vector < sizeof(names) / sizeof(names[0]) ? names[vector]
                                                     : "reserved";
}

/* Makes the interrupt return to the fault handler. */
static void divert(struct interrupt_frame *f, const struct fault *fault)
{
    f->rip = (uint64_t)fault_handler;
    f->rdi = (uint64_t)fault;
    /* Minus the return address that a call would have pushed. */
    f->rsp = (uint64_t)(recovery_stack + sizeof(recovery_stack)) - 8;
    f->rbp = 0;
    f->rflags = FLAG_INTERRUPTS | FLAG_ALWAYS_SET;
    fault_handler = NULL;
}

static void stop_code(struct interrupt_frame *f)
{
    static const struct fault fault = { "stopped", false, 0 };

    if (fault_handler && stoppable.stop && *stoppable.stop &&
        f->rip - stoppable.start < stoppable.size)
        divert(f, &fault);
}

static bool is_stack_overflow(const struct interrupt_frame *f, uint64_t address)
{
    return f->vector == VECTOR_PAGE_FAULT &&
           address - (uint64_t)current_guard < 4096;
}

/* These mean that the hardware or the kernel is faulty. */
static bool is_serious(const struct interrupt_frame *f)
{
    return stack_for(f->vector) == STACK_SERIOUS;
}

/* Recovers from an exception with the fault handler, if possible. */
static bool recover(struct interrupt_frame *f, uint64_t address)
{
    static struct fault fault;
    bool stack_overflow = is_stack_overflow(f, address);

    if (!fault_handler || !(f->rflags & FLAG_INTERRUPTS) || is_serious(f))
        return false;
    fault.name = stack_overflow ? "kernel stack overflow"
                                : cpu_exception_name(f->vector);
    fault.is_page_fault = f->vector == VECTOR_PAGE_FAULT && !stack_overflow;
    fault.address = address;

    divert(f, &fault);
    return true;
}

static void open_ports(struct cpu_tables *t, const struct port_range *ranges, uint64_t count,
                       bool open)
{
    for (uint64_t i = 0; i < count; i++)
        for (uint32_t n = 0; n < ranges[i].count; n++) {
            uint16_t port = ranges[i].first + n;
            uint8_t bit = 1 << port % 8;

            if (open)
                t->closed_ports[port / 8] &= ~bit;
            else
                t->closed_ports[port / 8] |= bit;
        }
}

struct user_exit cpu_run_user_mode(struct interrupt_frame *f, uint64_t *space,
                                   const struct port_range *ports, uint64_t port_count,
                                   const void *mark, bool once)
{
    struct cpu_tables *t = current_tables();
    bool first = t == &first_tables;

    interrupts_off();
    t->user_frame = *f;
    t->user_frame.cs = USER_CODE_SELECTOR;
    t->user_frame.ss = USER_DATA_SELECTOR;
    t->user_frame.rflags = (f->rflags & USER_FLAGS) | FLAG_INTERRUPTS | FLAG_ALWAYS_SET;
    t->user_tables = (uint64_t)space;
    t->leave_always = once || !first;
    __asm__ volatile("mov %%cr3, %0" : "=r"(kernel_tables));
    /* A process works the same on every processor, so it must not find the mark of the others. Only its
     * helpers do. interrupt_dispatch puts back what belongs to this processor. */
    __asm__ volatile("mov %0, %%fs" : : "r"(mark ? OTHER_PROCESSOR_MARK : DATA_SELECTOR));
    if (mark) {                 /* In user mode, gs keeps its address only with a segment for that. */
        __asm__ volatile("mov %0, %%gs" : : "r"(OTHER_PROCESSOR_MARK));
        write_msr(MSR_GS_BASE, (uint64_t)mark);
    }
    open_ports(t, ports, port_count, true);
    enter_user_mode(&t->user_frame, t->user_tables, &t->kernel_sp);
    open_ports(t, ports, port_count, false);
    *f = t->user_frame;
    if (first)                  /* On the others, they are only on while there is no work. */
        interrupts_on();
    return t->user_exit;
}

/* Makes the interrupt return to where the kernel entered user mode. */
static void leave(struct interrupt_frame *f, struct cpu_tables *t, uint64_t address)
{
    t->user_frame = *f;
    t->user_exit = (struct user_exit){ f->vector, address };
    f->rip = (uint64_t)leave_user_mode;
    f->cs = CODE_SELECTOR;
    f->ss = DATA_SELECTOR;
    f->rsp = t->kernel_sp;
    f->rflags = FLAG_ALWAYS_SET;
}

static bool from_user_mode(const struct interrupt_frame *f)
{
    return f->cs & 3;
}

static bool in_stoppable_code(const struct interrupt_frame *f)
{
    return f->rip - stoppable.start < stoppable.size;
}

/* Another processor only gets requests to wake up, and exceptions of the code that it runs. In user
 * mode, such a request interrupts the process. Machine code of the user ends if it has to stop. The
 * variables here are for the first processor. */
static void dispatch_other(struct interrupt_frame *f, struct cpu_tables *t,
                           uint64_t address)
{
    if (f->vector >= VECTOR_TIMER && f->vector != VECTOR_CALL) {
        if (f->vector != VECTOR_SPURIOUS)
            apic_end_interrupt();
        if (from_user_mode(f)) {
            leave(f, t, address);
            return;
        }
        if (f->vector != VECTOR_WAKE || !*t->stop || !in_stoppable_code(f))
            return;
    } else if (from_user_mode(f)) {
        leave(f, t, address);
        return;
    }
    /* The first one makes the area for machine code writable for a moment when it adds some, and
     * nothing there can run meanwhile. So this tries again. */
    if (f->vector == VECTOR_PAGE_FAULT && f->error & FAULT_FETCH && in_stoppable_code(f))
        return;

    f->rdx = f->vector == VECTOR_CALL ? f->rdi : address;
    f->rip = (uint64_t)t->recovery;
    f->rdi = (uint64_t)t->recovery_argument;
    f->rsi = f->vector;
    f->cs = CODE_SELECTOR;
    f->ss = DATA_SELECTOR;
    f->rsp = (uint64_t)t->recovery_stack - 8;
    f->rbp = 0;
    f->rflags = FLAG_ALWAYS_SET;
}

static uint64_t fault_address(void)     /* of the last page fault */
{
    uint64_t address;

    __asm__ volatile("mov %%cr2, %0" : "=r"(address));
    return address;
}

volatile bool interrupt_seen;

static void dispatch(struct interrupt_frame *f, struct cpu_tables *tables)
{
    if (tables != &first_tables && !is_serious(f)) {
        dispatch_other(f, tables, fault_address());
        return;
    }
    if (f->vector == VECTOR_CALL) {
        leave(f, tables, 0);
        return;
    }
    if (f->vector >= VECTOR_TIMER) {
        interrupt_seen = true;
        if (handlers[f->vector])
            handlers[f->vector](f->vector);
        if (f->vector != VECTOR_SPURIOUS)
            apic_end_interrupt();
        if (!from_user_mode(f))
            stop_code(f);
        else if (tables->leave_always || (stoppable.stop && *stoppable.stop))
            leave(f, tables, 0);
        return;
    }
    if (f->vector == VECTOR_BREAKPOINT) {
        kprintf("breakpoint at %p\n", (void *)f->rip);
        return;
    }

    uint64_t address = fault_address();
    /* Errors of a program in user mode do not affect the kernel. These two do not come from the
     * program. */
    if (from_user_mode(f) && f->vector != VECTOR_NMI &&
        f->vector != VECTOR_MACHINE_CHECK) {
        leave(f, tables, address);
        return;
    }
    if (recover(f, address))
        return;

    console_show_report();
    kprintf("\n*** CPU exception %lu: %s (error code %lx)\n",
            f->vector, cpu_exception_name(f->vector), f->error);

    if (f->vector == VECTOR_PAGE_FAULT)
        kprintf("faulting address %p\n", (void *)address);
    if (is_stack_overflow(f, address))
        kprintf("the kernel stack overflowed\n");

    kprintf("rip %016lx  rsp %016lx  flags %lx\n", f->rip, f->rsp, f->rflags);
    kprintf("rax %016lx  rbx %016lx\n", f->rax, f->rbx);
    kprintf("rcx %016lx  rdx %016lx\n", f->rcx, f->rdx);
    kprintf("rsi %016lx  rdi %016lx\n", f->rsi, f->rdi);
    kprintf("rbp %016lx  r8  %016lx\n", f->rbp, f->r8);
    kprintf("r9  %016lx  r10 %016lx\n", f->r9, f->r10);
    kprintf("r11 %016lx  r12 %016lx\n", f->r11, f->r12);
    kprintf("r13 %016lx  r14 %016lx\n", f->r13, f->r14);
    kprintf("r15 %016lx\n", f->r15);
    kprintf("System halted.\n");
    cpu_halt();
}

/* Returns the page tables to go on with, or 0 for those of the kernel. */
uint64_t interrupt_dispatch(struct interrupt_frame *f)
{
    struct cpu_tables *tables = current_tables();

    if (from_user_mode(f))
        load_marks(tables);
    dispatch(f, tables);
    return from_user_mode(f) ? tables->user_tables : 0;
}
