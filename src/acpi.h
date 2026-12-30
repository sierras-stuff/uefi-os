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

void acpi_init(const void *root_pointer);

/* Finds a table by its four-letter signature. Panics if it is missing. */
const void *acpi_find_table(const char *signature);

#endif
