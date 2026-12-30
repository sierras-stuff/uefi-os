#include "cpu/cpu.h"
#include "platform/pci.h"

enum { ADDRESS = 0xcf8, DATA = 0xcfc };

/* Offsets of the settings that every device has */
enum { ID = 0x00, COMMAND = 0x04, CLASS = 0x08, TYPE = 0x0c, AREAS = 0x10 };

enum { COMMAND_MEMORY = 1 << 1, COMMAND_BUS_MASTER = 1 << 2 };
enum { AREA_IS_PORTS = 1, AREA_IS_64_BIT = 4 };

static uint32_t pci_read(uint32_t device, uint32_t offset)
{
    outl(ADDRESS, 0x80000000 | device << 8 | offset);
    return inl(DATA);
}

static void pci_write(uint32_t device, uint32_t offset, uint32_t value)
{
    outl(ADDRESS, 0x80000000 | device << 8 | offset);
    outl(DATA, value);
}

bool pci_find(uint32_t class_code, unsigned area, uint64_t *address)
{
    /* The number is made of 8 bits of bus, 5 of slot and 3 of function. */
    for (uint32_t device = 0; device < 0x10000; device++) {
        if (pci_read(device, ID) == 0xffffffff) {
            if (device % 8 == 0)
                device += 7;    /* Without function 0, the slot is empty. */
            continue;
        }
        if (pci_read(device, CLASS) >> 8 == class_code) {
            uint32_t offset = AREAS + 4 * area;
            uint32_t low = pci_read(device, offset);

            if (low & AREA_IS_PORTS)
                return false;
            *address = low & ~0xfu;
            if (low & AREA_IS_64_BIT)
                *address |= (uint64_t)pci_read(device, offset + 4) << 32;

            /* The upper half holds status bits, which writing 0 leaves. */
            uint32_t command = pci_read(device, COMMAND) & 0xffff;
            pci_write(device, COMMAND,
                      command | COMMAND_MEMORY | COMMAND_BUS_MASTER);
            return true;
        }
        /* Most devices have only function 0, and may answer for all eight. */
        if (device % 8 == 0 && !(pci_read(device, TYPE) >> 16 & 0x80))
            device += 7;
    }
    return false;
}
