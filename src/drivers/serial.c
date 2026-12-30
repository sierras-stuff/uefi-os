#include <stdbool.h>

#include "cpu/cpu.h"
#include "drivers/input.h"
#include "drivers/serial.h"
#include "platform/apic.h"

enum { COM1 = 0x3f8, COM1_IRQ = 4 };

/* Registers, as offsets from the port */
enum {
    DATA = 0,
    INTERRUPT_ENABLE = 1,
    FIFO_CONTROL = 2,
    LINE_CONTROL = 3,
    MODEM_CONTROL = 4,
    LINE_STATUS = 5,
};

enum { RECEIVED = 0x01, CAN_SEND = 0x20 };      /* line status */

static bool present;

void serial_init(void)
{
    outb(COM1 + INTERRUPT_ENABLE, 0);
    outb(COM1 + LINE_CONTROL, 0x80);    /* select the baud rate divisor */
    outb(COM1 + DATA, 1);               /* 115200 baud */
    outb(COM1 + INTERRUPT_ENABLE, 0);
    outb(COM1 + LINE_CONTROL, 0x03);    /* 8 bits, no parity, 1 stop bit */
    outb(COM1 + FIFO_CONTROL, 0xc7);    /* enable and clear the FIFOs */

    /* In loopback mode a working port receives what it sends. */
    outb(COM1 + MODEM_CONTROL, 0x1e);
    outb(COM1 + DATA, 0xae);
    for (int i = 0; i < 100000 && !present; i++)
        present = (inb(COM1 + LINE_STATUS) & RECEIVED) &&
                  inb(COM1 + DATA) == 0xae;

    /* DTR, RTS, and the output that lets interrupts through */
    outb(COM1 + MODEM_CONTROL, 0x0b);
}

void serial_put(char c)
{
    if (!present)
        return;
    /* Stop waiting after a while, so that a faulty port cannot block the kernel. */
    for (int i = 0; i < 100000 && !(inb(COM1 + LINE_STATUS) & CAN_SEND); i++)
        ;
    outb(COM1 + DATA, c);
}

void serial_receive(void)
{
    while (present && !input_full() &&
           (inb(COM1 + LINE_STATUS) & RECEIVED)) {
        char c = inb(COM1 + DATA);

        /* Terminals send these for Enter and Backspace. */
        if (c == '\r')
            c = '\n';
        else if (c == 0x7f)
            c = '\b';
        /* Not ASCII. The keyboard uses these codes for keys with Shift. */
        else if (c & SHIFTED)
            continue;
        input_put(c);
    }
}

void serial_start_input(void)
{
    if (!present)
        return;
    irq_connect(COM1_IRQ, serial_receive);
    outb(COM1 + INTERRUPT_ENABLE, 1);
}
