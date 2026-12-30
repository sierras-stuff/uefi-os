/* Looks up the tables in which the firmware describes the hardware. */
#include <stdbool.h>
#include <stddef.h>
#include <string.h>

#include "cpu/cpu.h"
#include "display/console.h"
#include "memory/paging.h"
#include "platform/acpi.h"
#include "platform/apic.h"

struct root_pointer {
    char signature[8];
    uint8_t checksum;
    char oem[6];
    uint8_t revision;
    uint32_t old_table;
    uint32_t length;
    uint64_t table;
} __attribute__((packed));

struct root_table {
    struct acpi_header header;
    uint64_t tables[];
} __attribute__((packed));

static const struct root_table *root;

/* Tables may be outside of RAM, so they need mapping: first the header, to
 * learn the length, then all of it. */
static const void *map_table(uint64_t address)
{
    const struct acpi_header *header = map_device(address, sizeof(*header));

    return map_device(address, header->length);
}

static size_t table_count(void)
{
    return (root->header.length - sizeof(root->header)) / 8;
}

/* Returns a table, or NULL if it does not have this signature. */
static const struct acpi_header *table_if(size_t i, const char *signature)
{
    const struct acpi_header *table = (const void *)root->tables[i];

    return table && !memcmp(table->signature, signature, 4) ? table : NULL;
}

void acpi_init(const void *root_pointer)
{
    if (!root_pointer)
        panic("the firmware provides no ACPI tables");

    const struct root_pointer *pointer =
        map_device((uint64_t)root_pointer, sizeof(*pointer));
    root = map_table(pointer->table);
    for (size_t i = 0; i < table_count(); i++)
        if (root->tables[i])
            map_table(root->tables[i]);
}

const void *acpi_find_table(const char *signature)
{
    for (size_t i = 0; i < table_count(); i++) {
        const struct acpi_header *table = table_if(i, signature);
        if (table)
            return table;
    }
    return NULL;
}

/* Reads a small number in AML, the bytecode of ACPI. Returns what follows it, or
 * NULL if there is something else. */
static const uint8_t *read_number(const uint8_t *at, const uint8_t *end,
                                  uint8_t *value)
{
    enum { ZERO = 0x00, ONE = 0x01, BYTE_FOLLOWS = 0x0a };

    if (at < end && (*at == ZERO || *at == ONE)) {
        *value = *at;
        return at + 1;
    }
    if (at + 1 < end && *at == BYTE_FOLLOWS) {
        *value = at[1];
        return at + 2;
    }
    return NULL;
}

/* Looks for the definition of _S5, the state in which the computer is off. It is
 * a package (a list) whose first two numbers are the codes that turn it off.
 * Other definitions can be programs, which would take an AML interpreter, but
 * this one is a constant, so searching for its name is enough. */
static bool find_off_codes(const struct acpi_header *table, uint8_t codes[2])
{
    enum { PACKAGE = 0x12 };
    const uint8_t *at = (const uint8_t *)(table + 1);
    const uint8_t *end = (const uint8_t *)table + table->length;

    for (; at + 8 < end; at++) {
        if (memcmp(at, "_S5_", 4) || at[4] != PACKAGE)
            continue;
        /* The top two bits of the size tell how many more bytes it has. After
         * it comes the number of items. */
        const uint8_t *item = at + 5 + 1 + (at[5] >> 6) + 1;
        item = read_number(item, end, &codes[0]);
        if (item && read_number(item, end, &codes[1]))
            return true;
    }
    return false;
}

void acpi_power_off(void)
{
    enum { ACPI_ENABLED = 1 << 0, CODE_SHIFT = 10, CODE_MASK = 7 << 10,
           SLEEP = 1 << 13 };
    const struct acpi_fadt *fadt = acpi_find_table("FACP");
    uint8_t codes[2];

    if (!fadt)
        return;
    uint64_t dsdt = fadt->dsdt;
    if (fadt->header.length >= offsetof(struct acpi_fadt, dsdt_64) + 8 &&
        fadt->dsdt_64)
        dsdt = fadt->dsdt_64;
    if (!dsdt || !fadt->control_port_a)
        return;

    /* It is nearly always in the main table, but may be in a secondary one. */
    bool found = find_off_codes(map_table(dsdt), codes);
    for (size_t i = 0; !found && i < table_count(); i++) {
        const struct acpi_header *table = table_if(i, "SSDT");
        if (table)
            found = find_off_codes(table, codes);
    }
    if (!found)
        return;

    /* Until the OS asks for it, the firmware may keep control of power. */
    if (!(inw(fadt->control_port_a) & ACPI_ENABLED) && fadt->enable_port) {
        outb(fadt->enable_port, fadt->enable_value);
        for (int i = 0;
             i < 300 && !(inw(fadt->control_port_a) & ACPI_ENABLED); i++)
            sleep_ms(10);
    }

    uint16_t a = inw(fadt->control_port_a) & ~(CODE_MASK | SLEEP);
    outw(fadt->control_port_a, a | (codes[0] & 7) << CODE_SHIFT | SLEEP);
    if (fadt->control_port_b) {
        uint16_t b = inw(fadt->control_port_b) & ~(CODE_MASK | SLEEP);
        outw(fadt->control_port_b, b | (codes[1] & 7) << CODE_SHIFT | SLEEP);
    }
    sleep_ms(1000);             /* It may take a moment. */
}
