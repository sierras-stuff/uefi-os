/* Interrupt controllers. Each CPU core has a local APIC, which delivers
 * interrupts to it and contains a timer. I/O APICs collect the interrupts of
 * devices and send them to a local APIC. */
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
    LAPIC_TIMER = 0x320,
    LAPIC_LINT0 = 0x350,
    LAPIC_TIMER_INITIAL = 0x380,
    LAPIC_TIMER_CURRENT = 0x390,
    LAPIC_TIMER_DIVIDE = 0x3e0,
};
#define LAPIC_ENABLE         (1u << 8)
#define LAPIC_MASKED         (1u << 16)
#define LAPIC_TIMER_PERIODIC (1u << 17)
#define LAPIC_DIVIDE_BY_16   3

/* I/O APIC registers */
enum { IOAPIC_VERSION = 1, IOAPIC_ROUTES = 0x10 };
#define IOAPIC_ACTIVE_LOW (1u << 13)
#define IOAPIC_LEVEL      (1u << 15)

#define ACPI_TIMER_HZ 3579545

/* ACPI table that lists the interrupt controllers */
struct madt {
    struct acpi_header header;
    uint32_t lapic_address, flags;
    uint8_t entries[];
} __attribute__((packed));

enum { MADT_IOAPIC = 1, MADT_OVERRIDE = 2 };

struct madt_entry {
    uint8_t type, length;
    union {
        struct {
            uint8_t id, reserved;
            uint32_t address, first_input;
        } __attribute__((packed)) ioapic;
        struct {
            uint8_t bus, irq;
            uint32_t input;
            uint16_t flags;
        } __attribute__((packed)) override;
    };
} __attribute__((packed));

static volatile uint32_t *lapic;    /* NULL when in x2APIC mode. */
static volatile uint64_t milliseconds;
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

static void timer_interrupt(void)
{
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

static uint32_t ioapic_read(volatile uint32_t *ioapic, uint32_t reg)
{
    ioapic[0] = reg;
    return ioapic[4];
}

static void ioapic_write(volatile uint32_t *ioapic, uint32_t reg,
                         uint32_t value)
{
    ioapic[0] = reg;
    ioapic[4] = value;
}

static const struct madt_entry *next_entry(const struct madt *madt,
                                           const struct madt_entry *entry)
{
    const uint8_t *next = entry ? (const uint8_t *)entry + entry->length
                                : madt->entries;

    if (next + 2 > (const uint8_t *)madt + madt->header.length || !next[1])
        return NULL;
    return (const struct madt_entry *)next;
}

void irq_connect(unsigned irq, void (*handler)(void))
{
    const struct madt *madt = require_table("APIC");
    const struct madt_entry *e = NULL;
    uint32_t input = irq;
    uint32_t route = VECTOR_IRQ + irq;

    /* Most ISA interrupts use the input of the same number, and are active
     * high and edge triggered. The table lists the exceptions. */
    while ((e = next_entry(madt, e))) {
        if (e->type == MADT_OVERRIDE && e->override.irq == irq) {
            input = e->override.input;
            if ((e->override.flags & 3) == 3)
                route |= IOAPIC_ACTIVE_LOW;
            if ((e->override.flags >> 2 & 3) == 3)
                route |= IOAPIC_LEVEL;
        }
    }

    uint32_t cpu = lapic_read(LAPIC_ID);
    if (lapic)
        cpu >>= 24;
    cpu_set_interrupt_handler(VECTOR_IRQ + irq, handler);

    while ((e = next_entry(madt, e))) {
        if (e->type != MADT_IOAPIC || input < e->ioapic.first_input)
            continue;

        volatile uint32_t *ioapic = map_device(e->ioapic.address, 32);
        uint32_t n = input - e->ioapic.first_input;
        if (n > (ioapic_read(ioapic, IOAPIC_VERSION) >> 16 & 0xff))
            continue;
        ioapic_write(ioapic, IOAPIC_ROUTES + 2 * n + 1, cpu << 24);
        ioapic_write(ioapic, IOAPIC_ROUTES + 2 * n, route);
        return;
    }
    panic("no interrupt controller handles a device");
}
