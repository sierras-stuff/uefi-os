/* Reads settings.txt from the disk that the firmware has started this program from. It is a text with
 * lines such as "scale=2" and "resolution=1920x1200". Anything else in it is skipped. The desktop has a
 * program that writes it (src/user/settings.fs), and so can any editor on another computer. */
#include "boot/boot.h"
#include "boot/efi.h"

static const char *skip_blanks(const char *at, const char *end)
{
    while (at < end && (*at == ' ' || *at == '\t'))
        at++;
    return at;
}

/* Goes past the word if it is there. */
static bool skip_word(const char **at, const char *end, const char *word)
{
    const char *next = *at;

    for (; *word; word++, next++)
        if (next == end || *next != *word)
            return false;
    *at = next;
    return true;
}

/* A number of up to five digits, or 0 */
static uint32_t read_number(const char **at, const char *end)
{
    uint32_t n = 0;

    for (int digits = 0; *at < end && **at >= '0' && **at <= '9'; (*at)++)
        if (++digits <= 5)
            n = n * 10 + **at - '0';
        else
            n = 0;
    return n;
}

static bool read_name(const char **at, const char *end, const char *name)
{
    if (!skip_word(at, end, name))
        return false;
    *at = skip_blanks(*at, end);
    if (!skip_word(at, end, "="))
        return false;
    *at = skip_blanks(*at, end);
    return true;
}

void parse_settings(const char *text, uint64_t size, struct screen_settings *settings)
{
    const char *at = text, *end = text + size;

    while (at < end) {
        at = skip_blanks(at, end);
        if (read_name(&at, end, "scale")) {
            settings->scale = read_number(&at, end);
        } else if (read_name(&at, end, "resolution")) {
            uint32_t width = read_number(&at, end);
            uint32_t height = skip_word(&at, end, "x") ? read_number(&at, end) : 0;

            settings->width = height ? width : 0;
            settings->height = width ? height : 0;
        }
        while (at < end && *at++ != '\n')
            ;
    }
}

void read_settings(efi_handle image, struct efi_boot_services *bs, struct screen_settings *settings)
{
    static const struct efi_guid image_guid = EFI_LOADED_IMAGE_GUID, files_guid = EFI_FILE_SYSTEM_GUID;
    static char text[4096];
    struct efi_loaded_image *loaded;
    struct efi_file_system *files;
    struct efi_file *folder, *file;
    uint64_t size = sizeof(text);

    if (bs->handle_protocol(image, &image_guid, (void **)&loaded) != EFI_SUCCESS ||
        bs->handle_protocol(loaded->device, &files_guid, (void **)&files) != EFI_SUCCESS ||
        files->open_volume(files, &folder) != EFI_SUCCESS)
        return;
    if (folder->open(folder, &file, u"\\settings.txt", EFI_FILE_READ, 0) == EFI_SUCCESS) {
        if (file->read(file, &size, text) == EFI_SUCCESS) {
            settings->found = true;
            parse_settings(text, size, settings);
        }
        file->close(file);
    }
    folder->close(folder);
}
