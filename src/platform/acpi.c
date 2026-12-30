/* Looks up the tables in which the firmware describes the hardware. */
#include <stddef.h>
#include <string.h>

#include "display/console.h"
#include "memory/paging.h"
#include "platform/acpi.h"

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

const void *acpi_find_table(const char *signature, uint64_t n)
{
    for (size_t i = 0; i < table_count(); i++) {
        const struct acpi_header *table = (const void *)root->tables[i];

        if (table && !memcmp(table->signature, signature, 4) && n-- == 0)
            return table;
    }
    return NULL;
}
