#ifndef ACPI_H
#define ACPI_H

#include <stdint.h>

/* Every ACPI table starts with this. */
struct acpi_header {
    char signature[4];
    uint32_t length;            /* Of the whole table, in bytes. */
    uint8_t revision, checksum;
    char oem[6], oem_table[8];
    uint32_t oem_revision, creator, creator_revision;
} __attribute__((packed));

/* The "FACP" table, which describes the fixed hardware. All ports are 0 if they
 * do not exist. */
struct acpi_fadt {
    struct acpi_header header;
    uint32_t facs, dsdt;
    uint8_t reserved0, profile;
    uint16_t interrupt;
    uint32_t enable_port;
    uint8_t enable_value, disable_value, s4_value, performance_value;
    uint32_t event_port_a, event_port_b;
    uint32_t control_port_a, control_port_b;
    uint32_t control2_port;
    uint32_t timer_port;
    uint8_t unused[60];
    uint64_t dsdt_64;           /* Replaces dsdt, in newer versions. */
} __attribute__((packed));
_Static_assert(__builtin_offsetof(struct acpi_fadt, timer_port) == 76,
               "layout");
_Static_assert(__builtin_offsetof(struct acpi_fadt, dsdt_64) == 140,
               "layout");

/* Makes the tables accessible. Call before the functions below. */
void acpi_init(const void *root_pointer);

/* Finds a table by its four-letter signature. Returns NULL if it is missing. */
const void *acpi_find_table(const char *signature);

/* Turns the computer off. Returns only if that is not possible. */
void acpi_power_off(void);

#endif
