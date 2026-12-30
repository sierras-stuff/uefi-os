#ifndef DISK_H
#define DISK_H

#include <stdbool.h>
#include <stdint.h>

/* Driver for SATA disks. For safety it only uses a disk that starts with the
 * signature written by tools/make-disk.sh. All others are left alone. */

enum { SECTOR_SIZE = 512 };

/* Looks for our disk. Needs the timer. */
void disk_init(void);

/* The number of sectors, or 0 if there is no disk. */
uint64_t disk_sectors(void);

/* These return false if the disk reports an error or does not answer, or if the
 * range is not on the disk. Sizes are in bytes. Writing fills up the last
 * sector with zeros, and returns when the data is safely stored. */
bool disk_read(void *to, uint64_t size, uint64_t sector);
bool disk_write(const void *from, uint64_t size, uint64_t sector);

#endif
