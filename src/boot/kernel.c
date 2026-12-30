#include "boot/boot.h"
#include "cpu/cpu.h"
#include "display/console.h"
#include "display/graphics.h"
#include "drivers/disk.h"
#include "drivers/mouse.h"
#include "drivers/ps2.h"
#include "drivers/serial.h"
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

    cpu_init();
    __asm__ volatile("int3");   /* Shows that exceptions reach us and return. */

    memory_init(info);
    paging_init(info);
    memory_reclaim(info);
    test_pages();
    kprintf("memory: %lu pages free (%lu MiB)\n", pages_available(),
            pages_available() * PAGE_SIZE >> 20);

    acpi_init(info->acpi);
    apic_init();
    mouse_init(info->fb.width, info->fb.height);
    ps2_init();
    serial_start_input();
    interrupts_on();
    sleep_ms(20);               /* Hangs here if the timer does not work. */
    kprintf("timer: running\n");

    disk_init();
    if (our_disk_sectors())
        kprintf("disk: %lu KiB\n", our_disk_sectors() / 2);
    else
        kprintf("disk: none\n");

    graphics_init(&info->fb);
    forth_start(info);
}
