/* SATA disks through an AHCI controller. The driver sends one command at a time
 * and waits for it. */
#include <stddef.h>
#include <string.h>

#include "display/console.h"
#include "drivers/disk.h"
#include "memory/memory.h"
#include "memory/paging.h"
#include "platform/apic.h"
#include "platform/pci.h"

#define AHCI_CLASS 0x010601
enum { AHCI_AREA = 5, AHCI_SIZE = 0x1100 };

/* At the start of our disk, and in the first sector of a FAT disk that
 * tools/run-shared.py has made for us to change */
static const char signature[] = "UEFIOSFS";
static const char shared_signature[] = "UEFIOSRW";
enum { SHARED_SIGNATURE_AT = 3 };       /* The format has room for a name there. */

struct port {
    uint32_t command_list, command_list_high;
    uint32_t received, received_high;
    uint32_t interrupt_status, interrupt_enable;
    uint32_t command;
    uint32_t reserved0;
    uint32_t task_file;
    uint32_t device_type;
    uint32_t sata_status, sata_control, sata_error, sata_active;
    uint32_t issue;
    uint32_t reserved1[17];
};
_Static_assert(sizeof(struct port) == 0x80, "layout");

struct controller {
    uint32_t capabilities;
    uint32_t control;
    uint32_t interrupt_status;
    uint32_t ports_present;
    uint32_t reserved[60];
    struct port ports[32];
};

#define CAN_ADDRESS_64_BITS (1u << 31)      /* in capabilities */
#define CONTROL_AHCI_MODE   (1u << 31)
#define PORT_START          (1u << 0)
#define PORT_RECEIVE        (1u << 4)
#define PORT_RECEIVING      (1u << 14)
#define PORT_RUNNING        (1u << 15)
/* In interrupt_status: the disk reports an error, or one of three kinds of
 * trouble with memory or the cable. The command will not finish after any. */
#define PORT_ERROR          (0xfu << 27)
#define TASK_ERROR          (1u << 0)
#define TASK_WAITING        (1u << 3)
#define TASK_BUSY           (1u << 7)
#define DEVICE_IS_DISK      0x00000101

enum {
    ATA_READ = 0x25,
    ATA_WRITE = 0x35,
    ATA_FLUSH = 0xea,
    ATA_IDENTIFY = 0xec,
};

/* What the controller reads to carry out a command, in one page of memory */
struct command_memory {
    struct {
        uint32_t flags;
        uint32_t transferred;
        uint32_t table, table_high;
        uint32_t reserved[4];
    } list[32];
    uint8_t received[256];
    struct {
        uint8_t request[64];
        uint8_t atapi[16];
        uint8_t reserved[48];
        struct {
            uint32_t address, address_high;
            uint32_t reserved;
            uint32_t last_byte;
        } buffer;
    } table;
};
_Static_assert(offsetof(struct command_memory, received) == 1024, "layout");
_Static_assert(offsetof(struct command_memory, table) % 128 == 0, "layout");

enum {
    REQUEST_SIZE = 5,           /* in units of 4 bytes */
    LIST_WRITE = 1 << 6,
    LIST_ONE_BUFFER = 1 << 16,
    TIMEOUT_MS = 5000,
    BUFFER_PAGES = 16,
    BUFFER_SECTORS = BUFFER_PAGES * 4096 / SECTOR_SIZE,
    DISK_LIMIT = 9,             /* A name of a file has one digit for it. */
};

struct disk {
    volatile struct port *port;
    struct command_memory *memory;
    uint64_t sectors;
    bool writable;
};
static struct disk disks[DISK_LIMIT];
static unsigned count;                  /* how many there are */
static const struct disk *ours;
static uint8_t *buffer;                 /* All data passes through here. */

static bool wait_until_clear(volatile uint32_t *reg, uint32_t bits)
{
    uint64_t start = uptime_ms();

    while (*reg & bits)
        if (uptime_ms() - start > TIMEOUT_MS)
            return false;
    return true;
}

static bool stop(volatile struct port *p)
{
    p->command &= ~PORT_START;
    if (!wait_until_clear(&p->command, PORT_RUNNING))
        return false;
    p->command &= ~PORT_RECEIVE;
    return wait_until_clear(&p->command, PORT_RECEIVING);
}

static void start(const struct disk *disk)
{
    volatile struct port *p = disk->port;
    struct command_memory *memory = disk->memory;

    p->command_list = (uint64_t)memory->list;
    p->command_list_high = (uint64_t)memory->list >> 32;
    p->received = (uint64_t)memory->received;
    p->received_high = (uint64_t)memory->received >> 32;
    p->sata_error = UINT32_MAX;         /* Writing ones clears these. */
    p->interrupt_status = UINT32_MAX;
    p->command |= PORT_RECEIVE;
    p->command |= PORT_START;
}

/* Runs a command that transfers `count` sectors to or from the buffer. */
static bool run(const struct disk *disk, uint8_t command, uint64_t sector,
                uint32_t count)
{
    volatile struct port *port = disk->port;
    struct command_memory *memory = disk->memory;
    uint8_t request[4 * REQUEST_SIZE] = {
        0x27,                           /* This is a request to the disk, */
        0x80,                           /* with a command. */
        command, 0,
        sector, sector >> 8, sector >> 16,
        0x40,                           /* Address by sector number. */
        sector >> 24, sector >> 32, sector >> 40, 0,
        count, count >> 8,
    };

    if (!wait_until_clear(&port->task_file, TASK_BUSY | TASK_WAITING))
        return false;

    memset(&memory->table, 0, sizeof(memory->table));
    memcpy(memory->table.request, request, sizeof(request));
    memory->table.buffer.address = (uint64_t)buffer;
    memory->table.buffer.address_high = (uint64_t)buffer >> 32;
    memory->table.buffer.last_byte = count * SECTOR_SIZE - 1;

    memory->list[0].flags = REQUEST_SIZE |
                            (command == ATA_WRITE ? LIST_WRITE : 0) |
                            (count ? LIST_ONE_BUFFER : 0);
    memory->list[0].transferred = 0;
    memory->list[0].table = (uint64_t)&memory->table;
    memory->list[0].table_high = (uint64_t)&memory->table >> 32;

    port->interrupt_status = UINT32_MAX;
    /* The memory has to be written before the controller hears of it. */
    __asm__ volatile("mfence" : : : "memory");
    port->issue = 1;

    uint64_t started = uptime_ms();
    while (port->issue & 1) {
        if ((port->interrupt_status & PORT_ERROR) ||
            uptime_ms() - started > TIMEOUT_MS)
            break;
    }
    __asm__ volatile("" : : : "memory");
    if (!(port->issue & 1) && !(port->interrupt_status & PORT_ERROR) &&
        !(port->task_file & TASK_ERROR))
        return true;

    /* Restarting the port makes it accept commands again. */
    if (stop(port))
        start(disk);
    return false;
}

/* Whether the disk works. If so, it is ready for use, and the buffer has its first
 * sector. */
static bool try_disk(struct disk *disk)
{
    start(disk);
    if (!run(disk, ATA_IDENTIFY, 0, 1))
        return false;

    const uint16_t *identity = (const uint16_t *)buffer;
    /* Bit 12 is only meaningful if bits 15 and 14 are 01. */
    if ((identity[106] & 0xd000) == 0x5000)
        return false;                   /* The sectors are not 512 bytes. */
    memcpy(&disk->sectors, &identity[100], sizeof(disk->sectors));
    return disk->sectors && run(disk, ATA_READ, 0, 1);
}

void disk_init(void)
{
    uint64_t address;

    if (!pci_find(AHCI_CLASS, AHCI_AREA, &address))
        return;
    volatile struct controller *ahci = map_device(address, AHCI_SIZE);

    /* A page for the commands of each disk, and the buffer */
    uint8_t *pages = pages_alloc(DISK_LIMIT + BUFFER_PAGES);
    if (!pages)
        panic("disk: out of memory");
    /* Some controllers can only reach the first 4 GiB of memory. */
    if (!(ahci->capabilities & CAN_ADDRESS_64_BITS) &&
        (uint64_t)pages + (DISK_LIMIT + BUFFER_PAGES) * PAGE_SIZE > 1ull << 32)
        return;
    memset(pages, 0, DISK_LIMIT * PAGE_SIZE);
    buffer = pages + DISK_LIMIT * PAGE_SIZE;

    ahci->control |= CONTROL_AHCI_MODE;

    /* The firmware may have left ports running. Stop all of them first. */
    uint32_t usable = 0;
    for (int i = 0; i < 32; i++)
        if ((ahci->ports_present >> i & 1) && stop(&ahci->ports[i]))
            usable |= 1u << i;

    for (int i = 0; i < 32 && count < DISK_LIMIT; i++) {
        volatile struct port *p = &ahci->ports[i];

        if (!(usable >> i & 1) || (p->sata_status & 0xf) != 3 ||
            p->device_type != DEVICE_IS_DISK)
            continue;
        struct disk *disk = &disks[count];
        *disk = (struct disk){
            .port = p, .memory = (void *)(pages + count * PAGE_SIZE),
        };
        if (!try_disk(disk)) {
            stop(p);
            continue;
        }
        if (!ours && !memcmp(buffer, signature, sizeof(signature) - 1))
            ours = disk;
        disk->writable = disk == ours ||
                         !memcmp(buffer + SHARED_SIGNATURE_AT, shared_signature,
                                 sizeof(shared_signature) - 1);
        count++;
    }
}

unsigned disk_count(void)
{
    return count;
}

uint64_t disk_sectors(unsigned number)
{
    return number < count ? disks[number].sectors : 0;
}

bool disk_writable(unsigned number)
{
    return number < count && disks[number].writable;
}

void disk_allow_writing(unsigned number)
{
    if (number < count)
        disks[number].writable = true;
}

uint64_t our_disk_sectors(void)
{
    return ours ? ours->sectors : 0;
}

static bool on_disk(const struct disk *disk, uint64_t size, uint64_t sector)
{
    return sector <= disk->sectors &&
           size <= (disk->sectors - sector) * SECTOR_SIZE;
}

/* Copies through the buffer, as much at a time as fits in it. */
static bool transfer(const struct disk *disk, uint8_t command, uint8_t *at,
                     uint64_t size, uint64_t sector)
{
    if (!disk || !on_disk(disk, size, sector))
        return false;
    while (size) {
        uint64_t part = size < BUFFER_SECTORS * SECTOR_SIZE
                            ? size : BUFFER_SECTORS * SECTOR_SIZE;
        uint32_t count = (part + SECTOR_SIZE - 1) / SECTOR_SIZE;

        if (command == ATA_WRITE) {
            memcpy(buffer, at, part);
            memset(buffer + part, 0, count * SECTOR_SIZE - part);
        }
        if (!run(disk, command, sector, count))
            return false;
        if (command == ATA_READ)
            memcpy(at, buffer, part);
        at += part;
        size -= part;
        sector += count;
    }
    return true;
}

bool disk_read(void *to, uint64_t size, uint64_t sector, unsigned number)
{
    return number < count &&
           transfer(&disks[number], ATA_READ, to, size, sector);
}

bool disk_write(const void *from, uint64_t size, uint64_t sector, unsigned number)
{
    /* Writing does not change the data, so dropping the const is safe. */
    return disk_writable(number) &&
           transfer(&disks[number], ATA_WRITE, (uint8_t *)from, size, sector);
}

bool disk_flush(unsigned number)
{
    return number < count && run(&disks[number], ATA_FLUSH, 0, 0);
}

bool our_disk_read(void *to, uint64_t size, uint64_t sector)
{
    return transfer(ours, ATA_READ, to, size, sector);
}

bool our_disk_write(const void *from, uint64_t size, uint64_t sector)
{
    return transfer(ours, ATA_WRITE, (uint8_t *)from, size, sector) &&
           run(ours, ATA_FLUSH, 0, 0);
}
