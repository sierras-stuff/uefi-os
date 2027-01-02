/* The local APIC. Each processor has one, which delivers interrupts to it and contains a
 * timer. kernel/drivers/interrupts.fs has the I/O APICs, which send it those of devices. */
#include <stdbool.h>
#include <stddef.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "memory/paging.h"
#include "platform/acpi.h"
#include "platform/apic.h"

#define MSR_APIC_BASE    0x1b
#define APIC_BASE_X2APIC (1u << 10)
#define APIC_BASE_ENABLE (1u << 11)
#define MSR_X2APIC       0x800

/* Local APIC registers */
enum {
    LAPIC_ID = 0x20,
    LAPIC_PRIORITY = 0x80,
    LAPIC_END_INTERRUPT = 0xb0,
    LAPIC_SPURIOUS = 0xf0,
    LAPIC_COMMAND = 0x300,
    LAPIC_COMMAND_ID = 0x310,
    LAPIC_TIMER = 0x320,
    LAPIC_LINT0 = 0x350,
    LAPIC_TIMER_INITIAL = 0x380,
    LAPIC_TIMER_CURRENT = 0x390,
    LAPIC_TIMER_DIVIDE = 0x3e0,
};
#define LAPIC_ENABLE         (1u << 8)
#define LAPIC_SENDING        (1u << 12)
#define LAPIC_MASKED         (1u << 16)
#define LAPIC_TIMER_PERIODIC (1u << 17)
#define LAPIC_DIVIDE_BY_16   3

#define ACPI_TIMER_HZ 3579545

static volatile uint32_t *lapic;    /* NULL when in x2APIC mode. */
/* On a page of its own, which processes can read (see space_new) */
struct clock_page clock_page __attribute__((aligned(PAGE_SIZE)));
#define milliseconds clock_page.milliseconds
static void (*timer_handler)(void);

/* Finds an ACPI table that the kernel cannot do without. */
static const void *require_table(const char *signature)
{
    const void *table = acpi_find_table(signature, 0);

    if (!table) {
        kprintf("ACPI table %s: ", signature);
        panic("not found");
    }
    return table;
}

/* In x2APIC mode, which some firmware turns on, the registers are MSRs. */
static uint32_t lapic_read(unsigned reg)
{
    return lapic ? lapic[reg / 4] : read_msr(MSR_X2APIC + reg / 16);
}

static void lapic_write(unsigned reg, uint32_t value)
{
    if (lapic)
        lapic[reg / 4] = value;
    else
        write_msr(MSR_X2APIC + reg / 16, value);
}

void apic_end_interrupt(void)
{
    lapic_write(LAPIC_END_INTERRUPT, 0);
}

static void timer_interrupt(unsigned vector)
{
    (void)vector;
    milliseconds++;
    if (timer_handler)
        timer_handler();
}

void timer_connect(void (*handler)(void))
{
    timer_handler = handler;
}

uint64_t uptime_ms(void)
{
    return milliseconds;
}

void sleep_ms(uint64_t duration)
{
    uint64_t start = milliseconds;

    while (milliseconds - start < duration)
        wait_for_interrupt();
}

/* The speed of the local APIC timer is not documented anywhere the kernel can
 * read, so measure it against the ACPI timer, whose speed is fixed. */
static uint32_t lapic_ticks_per_ms(void)
{
    const struct acpi_fadt *fadt = require_table("FACP");
    uint16_t port = fadt->timer_port;
    uint32_t start, elapsed;

    if (!port)
        panic("no ACPI timer");

    start = inl(port);
    lapic_write(LAPIC_TIMER_INITIAL, UINT32_MAX);
    /* The ACPI timer may be only 24 bits wide. */
    while (((inl(port) - start) & 0xffffff) < ACPI_TIMER_HZ / 100)
        ;
    elapsed = UINT32_MAX - lapic_read(LAPIC_TIMER_CURRENT);

    return elapsed >= 10 ? elapsed / 10 : 1;
}

static void timer_start(void)
{
    lapic_write(LAPIC_TIMER, LAPIC_MASKED);
    lapic_write(LAPIC_TIMER_DIVIDE, LAPIC_DIVIDE_BY_16);
    uint32_t period = lapic_ticks_per_ms();

    cpu_set_interrupt_handler(VECTOR_TIMER, timer_interrupt);
    lapic_write(LAPIC_TIMER, VECTOR_TIMER | LAPIC_TIMER_PERIODIC);
    lapic_write(LAPIC_TIMER_INITIAL, period);
}

void apic_init(void)
{
    /* Silence the two interrupt controllers of the original PC. */
    outb(0x21, 0xff);
    outb(0xa1, 0xff);

    uint64_t base = read_msr(MSR_APIC_BASE);
    if (!(base & APIC_BASE_X2APIC))
        lapic = map_device(base & 0x000ffffffffff000, 4096);
    write_msr(MSR_APIC_BASE, base | APIC_BASE_ENABLE);

    lapic_write(LAPIC_PRIORITY, 0);
    lapic_write(LAPIC_LINT0, LAPIC_MASKED);
    lapic_write(LAPIC_SPURIOUS, LAPIC_ENABLE | VECTOR_SPURIOUS);
    timer_start();
}

void apic_init_other(void)
{
    uint64_t base = read_msr(MSR_APIC_BASE) | APIC_BASE_ENABLE;

    if (!lapic)                 /* All have to use the same mode. */
        base |= APIC_BASE_X2APIC;
    write_msr(MSR_APIC_BASE, base);
    lapic_write(LAPIC_PRIORITY, 0);
    lapic_write(LAPIC_SPURIOUS, LAPIC_ENABLE | VECTOR_SPURIOUS);
}

uint64_t apic_id(void)
{
    uint32_t id = lapic_read(LAPIC_ID);

    return lapic ? id >> 24 : id;
}

bool apic_send(uint64_t id, uint64_t request)
{
    if (!lapic) {
        /* What was written to memory before has to be visible to the other one. */
        __asm__ volatile("mfence" : : : "memory");
        write_msr(MSR_X2APIC + LAPIC_COMMAND / 16, id << 32 | request);
        return true;
    }
    if (id >= 255)              /* 255 would mean all of them. */
        return false;

    /* An interrupt that sends a request, too, must not come between these. */
    uint64_t flags;
    __asm__ volatile("pushfq; popq %0; cli" : "=r"(flags) : : "memory");
    lapic_write(LAPIC_COMMAND_ID, id << 24);
    lapic_write(LAPIC_COMMAND, request);
    while (lapic_read(LAPIC_COMMAND) & LAPIC_SENDING)
        ;
    __asm__ volatile("pushq %0; popfq" : : "r"(flags) : "memory", "cc");
    return true;
}
