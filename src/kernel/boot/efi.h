/* The small part of the UEFI specification that the boot code uses.
 * Services that are never called are declared as void * to keep the table layout. */
#ifndef EFI_H
#define EFI_H

#include <stdint.h>
#include <uchar.h>

#define EFIAPI __attribute__((ms_abi))

typedef uint64_t efi_status;
typedef void *efi_handle;

#define EFI_SUCCESS           0
#define EFI_ERROR(n)          ((1ull << 63) | (n))
#define EFI_INVALID_PARAMETER EFI_ERROR(2)

struct efi_guid {
    uint32_t a;
    uint16_t b, c;
    uint8_t d[8];
};

struct efi_table_header {
    uint64_t signature;
    uint32_t revision, header_size, crc32, reserved;
};

struct efi_text_output {
    void *reset;
    efi_status (EFIAPI *output_string)(struct efi_text_output *self,
                                       const char16_t *string);
};

enum efi_memory_type {
    EFI_RESERVED,
    EFI_LOADER_CODE,
    EFI_LOADER_DATA,
    EFI_BOOT_SERVICES_CODE,
    EFI_BOOT_SERVICES_DATA,
    EFI_RUNTIME_SERVICES_CODE,
    EFI_RUNTIME_SERVICES_DATA,
    EFI_CONVENTIONAL_MEMORY,
    EFI_UNUSABLE_MEMORY,
    EFI_ACPI_RECLAIM_MEMORY,
    EFI_ACPI_NVS_MEMORY,
};

/* Step through a memory map by its reported descriptor size. It can be larger than sizeof, as
 * firmware may extend the descriptors. */
struct efi_memory_descriptor {
    uint32_t type;
    uint64_t physical_start;
    uint64_t virtual_start;
    uint64_t pages;
    uint64_t attribute;
};

struct efi_boot_services {
    struct efi_table_header header;
    void *raise_tpl, *restore_tpl;
    void *allocate_pages, *free_pages;
    efi_status (EFIAPI *get_memory_map)(uint64_t *size, void *map,
                                        uint64_t *key,
                                        uint64_t *descriptor_size,
                                        uint32_t *descriptor_version);
    efi_status (EFIAPI *allocate_pool)(uint32_t type, uint64_t size, void **memory);
    void *free_pool;
    void *create_event, *set_timer, *wait_for_event;
    void *signal_event, *close_event, *check_event;
    void *install_protocol, *reinstall_protocol, *uninstall_protocol;
    efi_status (EFIAPI *handle_protocol)(efi_handle handle, const struct efi_guid *protocol,
                                         void **interface);
    void *reserved, *register_protocol_notify;
    void *locate_handle, *locate_device_path, *install_configuration_table;
    void *load_image, *start_image, *exit, *unload_image;
    efi_status (EFIAPI *exit_boot_services)(efi_handle image, uint64_t key);
    void *get_next_monotonic_count, *stall, *set_watchdog_timer;
    void *connect_controller, *disconnect_controller;
    void *open_protocol, *close_protocol, *open_protocol_information;
    void *protocols_per_handle, *locate_handle_buffer;
    efi_status (EFIAPI *locate_protocol)(const struct efi_guid *protocol,
                                         void *registration,
                                         void **interface);
};

struct efi_system_table {
    struct efi_table_header header;
    char16_t *vendor;
    uint32_t revision;
    efi_handle console_in_handle;
    void *console_in;
    efi_handle console_out_handle;
    struct efi_text_output *console_out;
    efi_handle standard_error_handle;
    struct efi_text_output *standard_error;
    void *runtime_services;
    struct efi_boot_services *boot_services;
    uint64_t configuration_count;
    struct efi_configuration_table *configuration;
};

/* Tables from other standards that the firmware passes along. */
struct efi_configuration_table {
    struct efi_guid guid;
    void *table;
};

#define EFI_ACPI_GUID \
    { 0x8868e871, 0xe4f1, 0x11d3, \
      { 0xbc, 0x22, 0x00, 0x80, 0xc7, 0x3c, 0x88, 0x81 } }

/* Graphics Output Protocol */
#define EFI_GOP_GUID \
    { 0x9042a9de, 0x23dc, 0x4a38, \
      { 0x96, 0xfb, 0x7a, 0xde, 0xd0, 0x80, 0x51, 0x6a } }

enum efi_pixel_format {
    EFI_PIXEL_RGBX,
    EFI_PIXEL_BGRX,
};

struct efi_gop_mode_info {
    uint32_t version;
    uint32_t width, height;
    uint32_t pixel_format;
    uint32_t masks[4];
    uint32_t pixels_per_scanline;
};

struct efi_gop {
    efi_status (EFIAPI *query_mode)(struct efi_gop *self, uint32_t number, uint64_t *info_size,
                                    struct efi_gop_mode_info **info);
    efi_status (EFIAPI *set_mode)(struct efi_gop *self, uint32_t number);
    void *blt;
    struct {
        uint32_t max_mode, mode;
        struct efi_gop_mode_info *info;
        uint64_t info_size;
        uint64_t framebuffer_base;
        uint64_t framebuffer_size;
    } *mode;
};

/* What the monitor says about itself: as the firmware uses it, or as it was read */
#define EFI_EDID_ACTIVE_GUID \
    { 0xbd8c1056, 0x9f36, 0x44ec, \
      { 0x92, 0xa8, 0xa6, 0x33, 0x7f, 0x81, 0x79, 0x86 } }
#define EFI_EDID_DISCOVERED_GUID \
    { 0x1c0c34f6, 0xd380, 0x41fa, \
      { 0xa0, 0x49, 0x8a, 0xd0, 0x6c, 0x1a, 0x66, 0xaa } }

struct efi_edid {
    uint32_t size;
    const uint8_t *data;
};

/* The disk that this program comes from, and its files */
#define EFI_LOADED_IMAGE_GUID \
    { 0x5b1b31a1, 0x9562, 0x11d2, \
      { 0x8e, 0x3f, 0x00, 0xa0, 0xc9, 0x69, 0x72, 0x3b } }
#define EFI_FILE_SYSTEM_GUID \
    { 0x964e5b22, 0x6459, 0x11d2, \
      { 0x8e, 0x39, 0x00, 0xa0, 0xc9, 0x69, 0x72, 0x3b } }
#define EFI_FILE_READ 1
#define EFI_FILE_DIRECTORY 0x10

struct efi_loaded_image {
    uint32_t revision;
    efi_handle parent;
    struct efi_system_table *system_table;
    efi_handle device;
};

struct efi_file {
    uint64_t revision;
    efi_status (EFIAPI *open)(struct efi_file *self, struct efi_file **file, const char16_t *name,
                              uint64_t mode, uint64_t attributes);
    efi_status (EFIAPI *close)(struct efi_file *self);
    void *delete;
    efi_status (EFIAPI *read)(struct efi_file *self, uint64_t *size, void *data);
};

struct efi_file_info {
    uint64_t size;              /* of this structure and the name */
    uint64_t file_size, size_on_disk;
    uint8_t times[3][16];
    uint64_t attribute;
    char16_t name[];
};

/* The sectors of a disk or of a partition */
#define EFI_BLOCK_IO_GUID \
    { 0x964e5b21, 0x6459, 0x11d2, \
      { 0x8e, 0x39, 0x00, 0xa0, 0xc9, 0x69, 0x72, 0x3b } }

struct efi_block_io {
    uint64_t revision;
    struct {
        uint32_t id;
        uint8_t removable, present, is_partition, read_only, caches_writes;
        uint32_t block_size;
    } *media;
    void *reset;
    efi_status (EFIAPI *read_blocks)(struct efi_block_io *self, uint32_t media, uint64_t block,
                                     uint64_t size, void *data);
};

struct efi_file_system {
    uint64_t revision;
    efi_status (EFIAPI *open_volume)(struct efi_file_system *self, struct efi_file **folder);
};

_Static_assert(__builtin_offsetof(struct efi_boot_services,
                                  allocate_pool) == 64, "layout");
_Static_assert(__builtin_offsetof(struct efi_file_info, name) == 80, "layout");
_Static_assert(__builtin_offsetof(struct efi_boot_services,
                                  handle_protocol) == 152, "layout");
_Static_assert(__builtin_offsetof(struct efi_boot_services,
                                  exit_boot_services) == 232, "layout");
_Static_assert(__builtin_offsetof(struct efi_boot_services,
                                  locate_protocol) == 320, "layout");
_Static_assert(__builtin_offsetof(struct efi_system_table,
                                  boot_services) == 96, "layout");

#endif
