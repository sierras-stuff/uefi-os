/* Reads the files of Forth into memory while the firmware still runs, from the disk that it has started
 * this program from. So the kernel needs no drivers for disks. It gets a list, and boot.fs looks for
 * each file there. */
#include "boot/boot.h"
#include "boot/efi.h"

enum { MAX_PATH = 200, MAX_DEPTH = 8 };

/* What reading a folder returns for each entry */
struct entry {
    struct efi_file_info info;
    char16_t more[256];         /* room for the name */
};

static struct efi_boot_services *services;
static struct boot_file **next_link;    /* where the address of the next file goes */
static char path[MAX_PATH];             /* without the name of the outermost folder */

struct efi_file *open_own_disk(efi_handle image, struct efi_boot_services *bs)
{
    static const struct efi_guid image_guid = EFI_LOADED_IMAGE_GUID, files_guid = EFI_FILE_SYSTEM_GUID;
    struct efi_loaded_image *loaded;
    struct efi_file_system *files;
    struct efi_file *folder;

    if (bs->handle_protocol(image, &image_guid, (void **)&loaded) != EFI_SUCCESS ||
        bs->handle_protocol(loaded->device, &files_guid, (void **)&files) != EFI_SUCCESS ||
        files->open_volume(files, &folder) != EFI_SUCCESS)
        return NULL;
    return folder;
}

/* The names that the firmware has for disks mean nothing to the drivers of the OS. The first sector of a
 * volume describes it, with a serial number, so the OS finds the same volume again by this sector. */
const uint8_t *read_first_sector(efi_handle image, struct efi_boot_services *bs)
{
    static const struct efi_guid image_guid = EFI_LOADED_IMAGE_GUID, blocks_guid = EFI_BLOCK_IO_GUID;
    static uint8_t block[4096] __attribute__((aligned(4096)));
    struct efi_loaded_image *loaded;
    struct efi_block_io *disk;

    if (bs->handle_protocol(image, &image_guid, (void **)&loaded) != EFI_SUCCESS ||
        bs->handle_protocol(loaded->device, &blocks_guid, (void **)&disk) != EFI_SUCCESS ||
        disk->media->block_size > sizeof(block) ||
        disk->read_blocks(disk, disk->media->id, 0, disk->media->block_size, block) != EFI_SUCCESS)
        return NULL;
    return block;
}

/* The kernel leaves memory of this type alone. A file that cannot be read is left out, and the kernel
 * reports it when it is needed. */
static void read_file(struct efi_file *file, uint64_t size, uint64_t path_length)
{
    struct boot_file *new;
    uint64_t done = 0;

    if (services->allocate_pool(EFI_LOADER_DATA, sizeof(*new) + path_length + size,
                                (void **)&new) != EFI_SUCCESS)
        return;
    new->next = NULL;
    new->name_length = path_length;
    new->size = size;
    for (uint64_t i = 0; i < path_length; i++)
        new->text[i] = path[i];
    while (done < size) {
        uint64_t part = size - done;

        if (file->read(file, &part, new->text + path_length + done) != EFI_SUCCESS || !part)
            return;
        done += part;
    }
    *next_link = new;
    next_link = &new->next;
}

static void read_folder(struct efi_file *folder, uint64_t path_length, int depth)
{
    /* One for each level, as the stack of the firmware is small */
    static struct entry entries[MAX_DEPTH];
    struct entry *entry = &entries[depth];

    for (;;) {
        uint64_t size = sizeof(*entry), length = path_length;
        const char16_t *name = entry->info.name;
        struct efi_file *file;

        if (folder->read(folder, &size, entry) != EFI_SUCCESS || !size)
            return;
        if (name[0] == '.')             /* the folder itself, and the one around it */
            continue;
        while (*name && *name < 128 && length < MAX_PATH - 1)
            path[length++] = *name++;
        if (*name || folder->open(folder, &file, entry->info.name, EFI_FILE_READ, 0) != EFI_SUCCESS)
            continue;
        if (!(entry->info.attribute & EFI_FILE_DIRECTORY)) {
            read_file(file, entry->info.file_size, length);
        } else if (depth + 1 < MAX_DEPTH) {
            path[length++] = '/';
            read_folder(file, length, depth + 1);
        }
        file->close(file);
    }
}

void read_files(struct efi_file *disk, struct efi_boot_services *bs, struct boot_file **files)
{
    struct efi_file *folder;

    services = bs;
    next_link = files;
    if (disk->open(disk, &folder, u"\\forth", EFI_FILE_READ, 0) != EFI_SUCCESS)
        return;
    read_folder(folder, 0, 0);
    folder->close(folder);
}
