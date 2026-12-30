#ifndef DISK_H
#define DISK_H

#include <stdbool.h>
#include <stdint.h>

/* Driver for SATA disks. Our disk is the one that starts with the signature written
 * by tools/make-disk.sh. All others can only be read, so nothing on them can come to
 * harm. */

enum { SECTOR_SIZE = 512 };

/* Looks for disks. Needs the timer. */
void disk_init(void);

/* All disks have a number, from 0. */
unsigned disk_count(void);

/* The number of sectors, or 0 if there is no such disk. */
uint64_t disk_sectors(unsigned number);
uint64_t our_disk_sectors(void);

/* These return false if the disk reports an error or does not answer, or if the
 * range is not on the disk. Sizes are in bytes. Writing fills up the last
 * sector with zeros, and returns when the data is safely stored. */
bool disk_read(void *to, uint64_t size, uint64_t sector, unsigned number);
bool our_disk_read(void *to, uint64_t size, uint64_t sector);
bool our_disk_write(const void *from, uint64_t size, uint64_t sector);

#endif
