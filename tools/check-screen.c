/* Runs src/kernel/boot/screen.c on this computer, with made up monitors, and checks which mode and
 * scale it chooses, also with settings. QEMU can imitate few of them. */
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
    const char *settings;           /* settings.txt */
} monitors[] = {
    { "a usual one", 531, { { 1920, 1080 }, { 1280, 720 } }, { 1920, 1080 }, 1, false, NULL },
    { "a laptop", 309, { { 1920, 1080 }, { 1280, 720 } }, { 1920, 1080 }, 1, false, NULL },
    { "27 inches, 1440 rows", 597, { { 2560, 1440 }, { 1280, 720 } }, { 2560, 1440 }, 1, false, NULL },
    { "27 inches, 4K", 597, { { 3840, 2160 }, { 2560, 1440 }, { 1920, 1080 }, { 1024, 768 } },
      { 1920, 1080 }, 1, false, NULL },
    { "4K without other modes", 597, { { 3840, 2160 } }, { 1920, 1080 }, 2, false, NULL },
    { "4K with modes of other shapes", 597, { { 3840, 2160 }, { 1920, 1200 }, { 1024, 768 } },
      { 1920, 1080 }, 2, false, NULL },
    { "4K, mode cannot be changed", 597, { { 3840, 2160 }, { 1920, 1080 } }, { 1920, 1080 }, 2, true, NULL },
    { "4K of unknown size", 0, { { 3840, 2160 } }, { 1920, 1080 }, 2, false, NULL },
    { "a television", 1210, { { 3840, 2160 } }, { 1920, 1080 }, 2, false, NULL },
    { "a small laptop", 286, { { 2560, 1600 }, { 1024, 768 } }, { 1280, 800 }, 2, false, NULL },
    { "2560 by 1600 of unknown size", 0, { { 2560, 1600 } }, { 2560, 1600 }, 1, false, NULL },
    { "a tablet", 260, { { 3000, 2000 } }, { 1500, 1000 }, 2, false, NULL },
    { "5K", 597, { { 5120, 2880 } }, { 2560, 1440 }, 2, false, NULL },
    { "8K of unknown size", 0, { { 7680, 4320 } }, { 1920, 1080 }, 4, false, NULL },
    { "an old one", 0, { { 1024, 768 } }, { 1024, 768 }, 1, false, NULL },
    { "4K with a scale", 597, { { 3840, 2160 } }, { 1280, 720 }, 3, false, "scale=3\n" },
    { "4K with a resolution", 597, { { 3840, 2160 }, { 1920, 1080 }, { 2560, 1440 } }, { 2560, 1440 }, 1, false,
      "# Comment\r\nresolution = 2560x1440\r\n" },
    { "4K, all of it", 597, { { 3840, 2160 }, { 1920, 1080 } }, { 3840, 2160 }, 1, false,
      "resolution=3840x2160\nscale=1" },
    { "4K, only the resolution", 597, { { 3840, 2160 }, { 1920, 1080 } }, { 1920, 1080 }, 2, false,
      "resolution=3840x2160" },
    { "a resolution that is not there", 531, { { 1920, 1080 } }, { 1920, 1080 }, 1, false, "resolution=1000x1000" },
    { "a scale that is too large", 531, { { 1920, 1080 } }, { 1920, 1080 }, 1, false, "scale=4" },
    { "damaged settings", 531, { { 1920, 1080 }, { 1280, 720 } }, { 1920, 1080 }, 1, false,
      "scale=\nscale=999999999999\nresolution=1280x\nresolution=x720\nresolution\n=\nscal" },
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
        if (m->settings)
            parse_settings(m->settings, strlen(m->settings), &fb.wanted);
        find_framebuffer(&services, &fb);
        if (fb.width != m->result.width || fb.height != m->result.height || fb.scale != m->scale ||
            fb.stride != state.info->width) {
            printf("FAIL: %s: %ux%u with scale %u\n", m->name, fb.width, fb.height, fb.scale);
            failed = 1;
        }
    }
    /* The list of resolutions has each once, the largest first, and no small ones. */
    static const struct monitor mixed = { "", 0, { { 1280, 800 }, { 1920, 1080 }, { 320, 200 }, { 1280, 800 },
        { 1280, 1024 }, { 2560, 1440 } }, { 0, 0 }, 0, false, NULL };
    static const struct size sorted[] = { { 2560, 1440 }, { 1920, 1080 }, { 1280, 1024 }, { 1280, 800 } };
    struct framebuffer fb = { 0 };
    connect(&mixed);
    find_framebuffer(&services, &fb);
    if (fb.resolution_count != 4 || memcmp(fb.resolutions, sorted, sizeof(sorted))) {
        printf("FAIL: the list of resolutions\n");
        failed = 1;
    }
    if (!failed)
        printf("PASS: the right size for %d monitors\n", count);
    return failed;
}
