#ifndef PCI_H
#define PCI_H

#include <stdbool.h>
#include <stdint.h>

/* Finds the first PCI device of a kind and lets it access memory. The class
 * code is 0xccssii: class, subclass and programming interface. Returns false if
 * there is none, or else the address of one of its six register areas. */
bool pci_find(uint32_t class_code, unsigned area, uint64_t *address);

#endif
