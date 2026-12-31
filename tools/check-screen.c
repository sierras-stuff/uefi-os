/* Runs src/kernel/boot/screen.c on this computer, with made up monitors, and checks which mode and
 * scale it chooses. QEMU can imitate few of them. */
#include <stdio.h>
#include <string.h>

#include "boot/boot.h"
#include "boot/efi.h"

struct size { uint32_t width, height; };

/* The first mode is the one that the firmware uses. */
static const struct monitor {
    const char *name;
    uint32_t millimetres;           /* 0 if it does not say */
    struct size modes[8];
    struct size result;
    uint32_t scale;
    bool stuck;                     /* The mode cannot be changed. */
} monitors[] = {
    { "a usual one", 531, { { 1920, 1080 }, { 1280, 720 } }, { 1920, 1080 }, 1, false },
    { "a laptop", 309, { { 1920, 1080 }, { 1280, 720 } }, { 1920, 1080 }, 1, false },
    { "27 inches, 1440 rows", 597, { { 2560, 1440 }, { 1280, 720 } }, { 2560, 1440 }, 1, false },
    { "27 inches, 4K", 597, { { 3840, 2160 }, { 2560, 1440 }, { 1920, 1080 }, { 1024, 768 } },
      { 1920, 1080 }, 1, false },
    { "4K without other modes", 597, { { 3840, 2160 } }, { 1920, 1080 }, 2, false },
    { "4K with modes of other shapes", 597, { { 3840, 2160 }, { 1920, 1200 }, { 1024, 768 } },
      { 1920, 1080 }, 2, false },
    { "4K, mode cannot be changed", 597, { { 3840, 2160 }, { 1920, 1080 } }, { 1920, 1080 }, 2, true },
    { "4K of unknown size", 0, { { 3840, 2160 } }, { 1920, 1080 }, 2, false },
    { "a television", 1210, { { 3840, 2160 } }, { 1920, 1080 }, 2, false },
    { "a small laptop", 286, { { 2560, 1600 }, { 1024, 768 } }, { 1280, 800 }, 2, false },
    { "2560 by 1600 of unknown size", 0, { { 2560, 1600 } }, { 2560, 1600 }, 1, false },
    { "a tablet", 260, { { 3000, 2000 } }, { 1500, 1000 }, 2, false },
    { "5K", 597, { { 5120, 2880 } }, { 2560, 1440 }, 2, false },
    { "8K of unknown size", 0, { { 7680, 4320 } }, { 1920, 1080 }, 4, false },
    { "an old one", 0, { { 1024, 768 } }, { 1024, 768 }, 1, false },
};

static const struct monitor *monitor;
static struct efi_gop_mode_info infos[8];
static uint8_t edid_data[128];
static struct efi_edid edid = { sizeof(edid_data), edid_data };
static struct efi_gop gop;
static __typeof__(*gop.mode) state;

static EFIAPI efi_status query_mode(struct efi_gop *self, uint32_t number, uint64_t *size,
                                    struct efi_gop_mode_info **info)
{
    if (number >= self->mode->max_mode)
        return EFI_INVALID_PARAMETER;
    *size = sizeof(**info);
    *info = &infos[number];
    return EFI_SUCCESS;
}

static EFIAPI efi_status set_mode(struct efi_gop *self, uint32_t number)
{
    if (monitor->stuck && number)
        return EFI_ERROR(7);
    self->mode->mode = number;
    self->mode->info = &infos[number];
    return EFI_SUCCESS;
}

static EFIAPI efi_status locate_protocol(const struct efi_guid *guid, void *registration, void **found)
{
    static const struct efi_guid gop_guid = EFI_GOP_GUID, edid_guid = EFI_EDID_DISCOVERED_GUID;

    (void)registration;
    if (!memcmp(guid, &gop_guid, sizeof(*guid)))
        *found = &gop;
    else if (!memcmp(guid, &edid_guid, sizeof(*guid)) && monitor->millimetres)
        *found = &edid;
    else
        return EFI_ERROR(14);
    return EFI_SUCCESS;
}

static void connect(const struct monitor *m)
{
    static const uint8_t start[8] = { 0, 255, 255, 255, 255, 255, 255, 0 };

    monitor = m;
    state.max_mode = 0;
    for (int i = 0; i < 8 && m->modes[i].width; i++) {
        infos[i] = (struct efi_gop_mode_info){
            .width = m->modes[i].width, .height = m->modes[i].height,
            .pixel_format = EFI_PIXEL_BGRX, .pixels_per_scanline = m->modes[i].width };
        state.max_mode++;
    }
    state.mode = 0;
    state.info = infos;
    state.framebuffer_base = 0x1000;
    gop.mode = (void *)&state;
    gop.query_mode = query_mode;
    gop.set_mode = set_mode;

    memset(edid_data, 0, sizeof(edid_data));
    memcpy(edid_data, start, sizeof(start));
    edid_data[54] = 1;
    edid_data[54 + 12] = m->millimetres;
    edid_data[54 + 14] = m->millimetres >> 8 << 4;
}

int main(void)
{
    static struct efi_boot_services services;
    int count = sizeof(monitors) / sizeof(monitors[0]), failed = 0;

    services.locate_protocol = locate_protocol;
    for (int i = 0; i < count; i++) {
        const struct monitor *m = &monitors[i];
        struct framebuffer fb = { 0 };

        connect(m);
        find_framebuffer(&services, &fb);
        if (fb.width != m->result.width || fb.height != m->result.height || fb.scale != m->scale ||
            fb.stride != state.info->width) {
            printf("FAIL: %s: %ux%u with scale %u\n", m->name, fb.width, fb.height, fb.scale);
            failed = 1;
        }
    }
    if (!failed)
        printf("PASS: the right size for %d monitors\n", count);
    return failed;
}
