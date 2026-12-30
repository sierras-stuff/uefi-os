/* UEFI entry point: collect what the kernel needs, then take over the machine
 * from the firmware. */
#include <elf.h>
#include <string.h>

#include "boot/boot.h"
#include "boot/efi.h"

/* linker.ld */
#define LINKER_SYMBOL extern __attribute__((visibility("hidden")))
LINKER_SYMBOL uint8_t image_base[];
LINKER_SYMBOL const Elf64_Rela rela_start[], rela_end[];

static uint8_t memory_map[64 * 1024] __attribute__((aligned(16)));
static struct boot_info info;

/* The firmware may load the program anywhere, so pointers stored in initialised data
 * need the load address added before anything uses them. */
static void relocate(void)
{
    for (const Elf64_Rela *r = rela_start; r < rela_end; r++)
        if (ELF64_R_TYPE(r->r_info) == R_X86_64_RELATIVE)
            *(uint64_t *)(image_base + r->r_offset) =
                (uint64_t)image_base + r->r_addend;
}

static void find_framebuffer(struct efi_boot_services *bs)
{
    static const struct efi_guid guid = EFI_GOP_GUID;
    struct efi_gop *gop;

    if (bs->locate_protocol(&guid, NULL, (void **)&gop) != EFI_SUCCESS)
        return;

    const struct efi_gop_mode_info *mode = gop->mode->info;
    if (mode->pixel_format != EFI_PIXEL_RGBX &&
        mode->pixel_format != EFI_PIXEL_BGRX)
        return;

    info.fb.pixels = (volatile uint32_t *)gop->mode->framebuffer_base;
    info.fb.width = mode->width;
    info.fb.height = mode->height;
    info.fb.stride = mode->pixels_per_scanline;
    info.fb.red_first = mode->pixel_format == EFI_PIXEL_RGBX;
}

static void find_acpi(const struct efi_system_table *st)
{
    static const struct efi_guid guid = EFI_ACPI_GUID;

    for (uint64_t i = 0; i < st->configuration_count; i++)
        if (!memcmp(&st->configuration[i].guid, &guid, sizeof(guid)))
            info.acpi = st->configuration[i].table;
}

static efi_status exit_boot_services(efi_handle image,
                                     struct efi_boot_services *bs)
{
    efi_status status;

    /* The key proves that the copy of the map is current. The first attempt
     * may itself change the map, in which case it is fetched once more. */
    for (int attempt = 0; attempt < 2; attempt++) {
        uint64_t key;
        uint32_t version;

        info.memory_map_size = sizeof(memory_map);
        status = bs->get_memory_map(&info.memory_map_size, memory_map, &key,
                                    &info.descriptor_size, &version);
        if (status != EFI_SUCCESS)
            return status;

        status = bs->exit_boot_services(image, key);
        if (status != EFI_INVALID_PARAMETER)
            return status;
    }
    return status;
}

EFIAPI efi_status efi_main(efi_handle image, struct efi_system_table *st)
{
    relocate();
    info.memory_map = memory_map;
    find_framebuffer(st->boot_services);
    find_acpi(st);

    efi_status status = exit_boot_services(image, st->boot_services);
    if (status != EFI_SUCCESS) {
        st->console_out->output_string(st->console_out,
            u"uefi-os: could not exit boot services\r\n");
        return status;
    }

    enter_kernel(&info);
}
