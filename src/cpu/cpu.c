#include "cpu/cpu.h"
#include "display/console.h"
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
enum { FLAG_ALWAYS_SET = 1 << 1, FLAG_INTERRUPTS = 1 << 9 };
/* The flags that programs may change: the results of arithmetic, and the direction */
enum { USER_FLAGS = 0xcd5 };

/* For data that the CPU needs while the page tables of user mode are in use */
#define CPU_DATA __attribute__((section(".data.cpu")))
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
void interrupt_dispatch(struct interrupt_frame *frame);
void enter_user_mode(struct interrupt_frame *frame);
void leave_user_mode(void);
#define ENTRY_DATA extern __attribute__((visibility("hidden")))
ENTRY_DATA uint64_t kernel_tables, user_tables, kernel_sp;

static void (*handlers[VECTOR_COUNT])(void);
static void (*fault_handler)(const struct fault *);
static const uint8_t *current_guard = stack_guard;
static struct {
    uint64_t start, size;
    const volatile bool *stop;
} stoppable;
static CPU_BSS struct idt_entry idt[256];
static CPU_BSS struct tss tss;
static CPU_BSS struct interrupt_frame user_frame;
static struct user_exit user_exit;

/* Handlers do not run on the kernel stack, because that may be nearly full.
 * An exception can happen in an interrupt handler, and a serious problem in
 * either, so each of these has a stack of its own. */
enum { STACK_SERIOUS = 1, STACK_EXCEPTION, STACK_INTERRUPT, STACK_COUNT };
static CPU_BSS uint8_t handler_stacks[STACK_COUNT - 1][16 * 1024]
    __attribute__((aligned(16)));
uint8_t recovery_stack[RECOVERY_STACK_SIZE] __attribute__((aligned(16)));

static CPU_DATA uint64_t gdt[] = {
    0,
    0x00af9b000000ffff,     /* 64-bit kernel code */
    0x00cf93000000ffff,     /* kernel data */
    0, 0,                   /* TSS, filled in by gdt_init */
    0x00cff3000000ffff,     /* data for user mode */
    0x00affb000000ffff,     /* 64-bit code for user mode */
};

static void gdt_init(void)
{
    uint64_t base = (uint64_t)&tss;
    uint64_t limit = sizeof(tss) - 1;

    for (int i = 0; i < STACK_COUNT - 1; i++)
        tss.ist[i] = (uint64_t)(handler_stacks[i] + sizeof(handler_stacks[i]));
    tss.iomap_base = sizeof(tss);

    gdt[3] = limit | (base & 0xffffff) << 16 | 0x89ull << 40 |
             (base >> 24 & 0xff) << 56;
    gdt[4] = base >> 32;

    struct table_register gdtr = { sizeof(gdt) - 1, (uint64_t)gdt };
    load_gdt(&gdtr, CODE_SELECTOR, DATA_SELECTOR, TSS_SELECTOR);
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

    struct table_register idtr = { sizeof(idt) - 1, (uint64_t)idt };
    __asm__ volatile("lidt %0" : : "m"(idtr));
}

void cpu_init(void)
{
    gdt_init();
    idt_init();
}

void cpu_set_interrupt_handler(unsigned vector, void (*handler)(void))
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

void cpu_reset(void)
{
    interrupts_off();
    outb(0x64, 0xfe);           /* Ask the keyboard controller to do it. */
    for (int i = 0; i < 100000; i++)
        inb(0x64);              /* Give it time. */

    /* If that did not work: with no interrupt table, an exception makes the
     * CPU give up and reset. */
    struct table_register none = { 0, 0 };
    __asm__ volatile("lidt %0; int3" : : "m"(none));
    cpu_halt();
}

void cpu_halt(void)
{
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

/* Recovers from an exception with the fault handler, if possible. */
static bool recover(struct interrupt_frame *f, uint64_t address)
{
    static struct fault fault;
    bool stack_overflow = is_stack_overflow(f, address);

    if (!fault_handler || !(f->rflags & FLAG_INTERRUPTS))
        return false;
    /* These mean that the hardware or the kernel is in trouble. */
    if (f->vector == VECTOR_NMI || f->vector == VECTOR_MACHINE_CHECK ||
        f->vector == VECTOR_DOUBLE_FAULT)
        return false;

    fault.name = stack_overflow ? "kernel stack overflow"
                                : cpu_exception_name(f->vector);
    fault.is_page_fault = f->vector == VECTOR_PAGE_FAULT && !stack_overflow;
    fault.address = address;

    divert(f, &fault);
    return true;
}

struct user_exit cpu_run_user_mode(struct interrupt_frame *f, uint64_t *space)
{
    struct user_exit result;

    interrupts_off();
    user_frame = *f;
    user_frame.cs = USER_CODE_SELECTOR;
    user_frame.ss = USER_DATA_SELECTOR;
    user_frame.rflags = (f->rflags & USER_FLAGS) | FLAG_INTERRUPTS | FLAG_ALWAYS_SET;
    __asm__ volatile("mov %%cr3, %0" : "=r"(kernel_tables));
    user_tables = (uint64_t)space;
    enter_user_mode(&user_frame);
    *f = user_frame;
    result = user_exit;
    interrupts_on();
    return result;
}

/* Makes the interrupt return to where the kernel entered user mode. */
static void leave(struct interrupt_frame *f, uint64_t address)
{
    user_frame = *f;
    user_exit = (struct user_exit){ f->vector, address };
    f->rip = (uint64_t)leave_user_mode;
    f->cs = CODE_SELECTOR;
    f->ss = DATA_SELECTOR;
    f->rsp = kernel_sp;
    f->rflags = FLAG_ALWAYS_SET;
}

static bool from_user_mode(const struct interrupt_frame *f)
{
    return f->cs & 3;
}

void interrupt_dispatch(struct interrupt_frame *f)
{
    if (f->vector == VECTOR_CALL) {
        leave(f, 0);
        return;
    }
    if (f->vector >= VECTOR_TIMER) {
        if (handlers[f->vector])
            handlers[f->vector]();
        if (f->vector != VECTOR_SPURIOUS)
            apic_end_interrupt();
        if (!from_user_mode(f))
            stop_code(f);
        else if (stoppable.stop && *stoppable.stop)
            leave(f, 0);
        return;
    }
    if (f->vector == VECTOR_BREAKPOINT) {
        kprintf("breakpoint at %p\n", (void *)f->rip);
        return;
    }

    uint64_t address;       /* of the last page fault */
    __asm__ volatile("mov %%cr2, %0" : "=r"(address));
    /* Whatever a program does wrong in user mode is no problem for the kernel. These
     * two do not come from the program. */
    if (from_user_mode(f) && f->vector != VECTOR_NMI &&
        f->vector != VECTOR_MACHINE_CHECK) {
        leave(f, address);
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
