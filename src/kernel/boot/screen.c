/* Chooses how the screen is used. Text and windows have fixed sizes in pixels, which are too
 * small on screens with very many of them. On these, a lower resolution is used if the monitor
 * offers one of the right size and shape. Otherwise the kernel draws each pixel several times.
 * The user can decide otherwise, see settings.c. */
#include "boot/boot.h"
#include "boot/efi.h"

enum {
    MIN_WIDTH = 1280, MIN_HEIGHT = 720,     /* What the desktop should have at least */
    USUAL_DPI = 96,
    MANY_ROWS = 1800,                       /* for a monitor that does not tell its size */
};

static uint32_t distance(uint32_t a, uint32_t b)
{
    return a > b ? a - b : b - a;
}

/* The width of the picture in millimetres, or 0 if it is not known. The monitor describes itself
 * in 128 bytes called EDID. At 54 is its best mode, with the size. */
static uint32_t picture_width(const struct efi_edid *edid)
{
    static const uint8_t start[8] = { 0, 255, 255, 255, 255, 255, 255, 0 };

    if (!edid || edid->size < 128 || !edid->data)
        return 0;
    for (int i = 0; i < 8; i++)
        if (edid->data[i] != start[i])
            return 0;

    const uint8_t *mode = edid->data + 54;
    uint32_t width = 0, height = 0;
    if (mode[0] || mode[1]) {
        width = mode[12] | (mode[14] >> 4) << 8;
        height = mode[13] | (mode[14] & 15) << 8;
    }
    if (!width)
        width = edid->data[21] * 10;
    /* Some give only the shape here. A television is watched from further away, so its size does
     * not help. */
    if (width < 100 || width > 1000 || (width == 160 && height == 90))
        return 0;
    return width;
}

/* How many times larger everything should be */
static uint32_t wanted_scale(uint32_t width, uint32_t height, uint32_t millimetres)
{
    uint32_t most = width / MIN_WIDTH < height / MIN_HEIGHT ? width / MIN_WIDTH
                                                             : height / MIN_HEIGHT;
    uint32_t scale = height < MANY_ROWS ? 1 : height < 3240 ? 2 : height / 1080;

    if (millimetres)            /* rounds up from 1.35 */
        scale = (width * 254 / (millimetres * 10) + USUAL_DPI * 65 / 100) / USUAL_DPI;
    if (scale > most)
        scale = most;
    return scale ? scale : 1;
}

static bool usable(const struct efi_gop_mode_info *mode)
{
    return mode->pixel_format == EFI_PIXEL_RGBX || mode->pixel_format == EFI_PIXEL_BGRX;
}

/* The number of the mode that is closest to the wanted size and has the shape of the current
 * one, or -1. */
static int64_t smaller_mode(struct efi_gop *gop, uint32_t width, uint32_t height, uint32_t scale)
{
    int64_t best = -1;
    uint32_t wanted = width / scale, best_distance = wanted / 7;

    for (uint32_t i = 0; i < gop->mode->max_mode; i++) {
        struct efi_gop_mode_info *mode;
        uint64_t size;

        if (gop->query_mode(gop, i, &size, &mode) != EFI_SUCCESS || !usable(mode))
            continue;
        uint64_t across = (uint64_t)mode->width * height, down = (uint64_t)mode->height * width;
        uint64_t difference = across > down ? across - down : down - across;
        if (mode->width >= MIN_WIDTH && mode->height >= MIN_HEIGHT && difference <= down / 50 &&
            distance(mode->width, wanted) < best_distance) {
            best = i;
            best_distance = distance(mode->width, wanted);
        }
    }
    return best;
}

/* Lists the resolutions that are large enough, for the settings program. */
static void list_resolutions(struct efi_gop *gop, struct framebuffer *fb)
{
    for (uint32_t i = 0; i < gop->mode->max_mode; i++) {
        struct efi_gop_mode_info *mode;
        uint64_t size;
        uint32_t at = 0;

        if (gop->query_mode(gop, i, &size, &mode) != EFI_SUCCESS || !usable(mode) ||
            mode->width < LEAST_WIDTH || mode->height < LEAST_HEIGHT)
            continue;
        while (at < fb->resolution_count &&
               (fb->resolutions[at].width > mode->width ||
                (fb->resolutions[at].width == mode->width && fb->resolutions[at].height > mode->height)))
            at++;
        if (at == MAX_RESOLUTIONS ||
            (at < fb->resolution_count && fb->resolutions[at].width == mode->width &&
             fb->resolutions[at].height == mode->height))
            continue;
        if (fb->resolution_count < MAX_RESOLUTIONS)
            fb->resolution_count++;
        for (uint32_t j = fb->resolution_count - 1; j > at; j--)
            fb->resolutions[j] = fb->resolutions[j - 1];
        fb->resolutions[at].width = mode->width;
        fb->resolutions[at].height = mode->height;
    }

    /* If there are too many, the usual one must not be missing. It is then smaller than all of these. */
    const struct efi_gop_mode_info *usual = gop->mode->info;
    if (fb->resolution_count < MAX_RESOLUTIONS)
        return;
    for (uint32_t i = 0; i < MAX_RESOLUTIONS; i++)
        if (fb->resolutions[i].width == usual->width && fb->resolutions[i].height == usual->height)
            return;
    fb->resolutions[MAX_RESOLUTIONS - 1].width = usual->width;
    fb->resolutions[MAX_RESOLUTIONS - 1].height = usual->height;
}

/* Uses the resolution that the user wants, if there is one. */
static bool use_wanted_mode(struct efi_gop *gop, const struct screen_settings *wanted)
{
    for (uint32_t i = 0; wanted->width && i < gop->mode->max_mode; i++) {
        struct efi_gop_mode_info *mode;
        uint64_t size;

        if (gop->query_mode(gop, i, &size, &mode) == EFI_SUCCESS && usable(mode) &&
            mode->width == wanted->width && mode->height == wanted->height)
            return i == gop->mode->mode || gop->set_mode(gop, i) == EFI_SUCCESS;
    }
    return false;
}

/* Uses a lower resolution if that makes everything large enough. Returns the scale that is still needed. */
static uint32_t choose_mode(struct efi_gop *gop, uint32_t millimetres)
{
    uint32_t width = gop->mode->info->width, height = gop->mode->info->height;
    uint32_t before = gop->mode->mode;
    uint32_t scale = wanted_scale(width, height, millimetres);

    if (scale > 1) {
        int64_t mode = smaller_mode(gop, width, height, scale);
        if (mode >= 0) {
            if (gop->set_mode(gop, mode) == EFI_SUCCESS)
                return 1;
            gop->set_mode(gop, before);
        }
    }
    return scale;
}

void find_framebuffer(struct efi_boot_services *bs, struct framebuffer *fb)
{
    static const struct efi_guid gop_guid = EFI_GOP_GUID, edid_guids[] = {
        EFI_EDID_ACTIVE_GUID, EFI_EDID_DISCOVERED_GUID
    };
    struct efi_gop *gop;
    struct efi_edid *edid = NULL;

    if (bs->locate_protocol(&gop_guid, NULL, (void **)&gop) != EFI_SUCCESS)
        return;
    for (int i = 0; i < 2 && !edid; i++)
        if (bs->locate_protocol(&edid_guids[i], NULL, (void **)&edid) != EFI_SUCCESS)
            edid = NULL;

    uint32_t millimetres = picture_width(edid), scale;

    list_resolutions(gop, fb);
    if (use_wanted_mode(gop, &fb->wanted))
        scale = wanted_scale(gop->mode->info->width, gop->mode->info->height, millimetres);
    else
        scale = choose_mode(gop, millimetres);

    const struct efi_gop_mode_info *mode = gop->mode->info;
    if (!usable(mode))
        return;
    fb->automatic_scale = scale;
    if (fb->wanted.scale && (fb->wanted.scale == 1 || (mode->width / fb->wanted.scale >= LEAST_WIDTH &&
                                                       mode->height / fb->wanted.scale >= LEAST_HEIGHT)))
        scale = fb->wanted.scale;
    fb->pixels = (volatile uint32_t *)gop->mode->framebuffer_base;
    fb->full_width = mode->width;
    fb->full_height = mode->height;
    fb->width = mode->width / scale;
    fb->height = mode->height / scale;
    fb->stride = mode->pixels_per_scanline;
    fb->scale = scale;
    fb->red_first = mode->pixel_format == EFI_PIXEL_RGBX;
}
