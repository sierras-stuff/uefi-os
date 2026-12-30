#include "boot.h"
#include "console.h"
#include "cpu.h"
#include "efi.h"

static void report_memory(const struct boot_info *info)
{
    uint64_t free = 0, reclaimable = 0;

    for (uint64_t at = 0; at < info->memory_map_size;
         at += info->descriptor_size) {
        const struct efi_memory_descriptor *d =
            (const void *)(info->memory_map + at);

        if (d->type == EFI_CONVENTIONAL_MEMORY)
            free += d->pages;
        else if (d->type == EFI_BOOT_SERVICES_CODE ||
                 d->type == EFI_BOOT_SERVICES_DATA)
            reclaimable += d->pages;
    }
    /* UEFI pages are 4 KiB, so 256 of them make a MiB. */
    kprintf("memory: %lu MiB free, %lu MiB left behind by the firmware\n",
            free / 256, reclaimable / 256);
}

/* Entered on our own stack, with interrupts off and the firmware gone. */
void kernel_main(const struct boot_info *info)
{
    console_init(&info->fb);
    kprintf("uefi-os\n\n");

    if (info->fb.pixels)
        kprintf("display: %ux%u at %p\n", info->fb.width, info->fb.height,
                (void *)info->fb.pixels);
    else
        kprintf("display: none, using serial only\n");
    report_memory(info);

    cpu_init();
    __asm__ volatile("int3");   /* Shows that exceptions reach us and return. */

    kprintf("\nReady. Nothing left to do, halting.\n");
    cpu_halt();
}
