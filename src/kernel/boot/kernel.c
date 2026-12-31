#include "boot/boot.h"
#include "cpu/cpu.h"
#include "display/console.h"
#include "forth/forth.h"
#include "memory/memory.h"
#include "memory/paging.h"
#include "platform/acpi.h"
#include "platform/apic.h"

/* A quick check that the page allocator works on this machine. */
static void test_pages(void)
{
    uint64_t before = pages_available();
    uint64_t *one = pages_alloc(1);
    uint64_t *run = pages_alloc(8);

    if (!one || !run || pages_available() != before - 9)
        panic("page allocator: allocation failed");

    *one = 1;
    for (uint64_t i = 0; i < 8 * PAGE_SIZE / sizeof(*run); i++)
        run[i] = i;
    if (*one != 1)
        panic("page allocator: allocations overlap");

    pages_free(one, 1);
    pages_free(run, 8);
    if (pages_available() != before)
        panic("page allocator: pages were lost");
}

/* Entered on the stack of the kernel, with interrupts off and the firmware gone. */
void kernel_main(const struct boot_info *info)
{
    console_init(&info->fb);
    kprintf("uefi-os\n\n");

    if (info->fb.pixels && info->fb.scale > 1)
        kprintf("display: %ux%u at %p, enlarged %u times\n", info->fb.width, info->fb.height,
                (void *)info->fb.pixels, info->fb.scale);
    else if (info->fb.pixels)
        kprintf("display: %ux%u at %p\n", info->fb.width, info->fb.height,
                (void *)info->fb.pixels);
    else
        kprintf("display: none, using serial only\n");

    if (info->fb.wanted.found)
        kprintf("settings: settings.txt has been read\n");
    if (info->fb.wanted.width && (info->fb.full_width != info->fb.wanted.width ||
                                  info->fb.full_height != info->fb.wanted.height))
        kprintf("settings: the screen has no resolution %ux%u\n", info->fb.wanted.width, info->fb.wanted.height);
    if (info->fb.wanted.scale && info->fb.scale != info->fb.wanted.scale)
        kprintf("settings: scale %u does not fit this screen\n", info->fb.wanted.scale);

    cpu_init();
    __asm__ volatile("int3");   /* Shows that exceptions reach the kernel and return. */

    memory_init(info);
    paging_init(info);
    memory_reclaim(info);
    test_pages();
    kprintf("memory: %lu pages free (%lu MiB)\n", pages_available(),
            pages_available() * PAGE_SIZE >> 20);

    acpi_init(info->acpi);
    apic_init();
    interrupts_on();
    sleep_ms(20);               /* Hangs here if the timer does not work. */
    kprintf("timer: running\n");

    forth_start(info);
}
