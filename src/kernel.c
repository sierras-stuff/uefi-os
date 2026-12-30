#include "acpi.h"
#include "apic.h"
#include "boot.h"
#include "console.h"
#include "cpu.h"
#include "input.h"
#include "keyboard.h"
#include "memory.h"
#include "paging.h"
#include "serial.h"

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
    keyboard_init();
    serial_start_input();
    interrupts_on();
    sleep_ms(20);               /* Hangs here if the timer does not work. */
    kprintf("timer: running\n");

    kprintf("\nReady. Type something.\n");
    for (;;) {
        console_show_cursor(true);
        char c = input_get();
        console_show_cursor(false);

        if (c == CONTROL_C) {
            input_interrupted = false;
            kprintf("^C\n");
        } else if (c == '\b') {
            console_erase();
        } else {
            console_put(c);
        }
    }
}
