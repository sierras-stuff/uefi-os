#include <stdbool.h>
#include <stdint.h>

#include "cpu/cpu.h"
#include "drivers/keyboard.h"
#include "drivers/mouse.h"
#include "drivers/ps2.h"
#include "platform/apic.h"

enum { DATA = 0x60, STATUS = 0x64, COMMAND = 0x64 };
enum { KEYBOARD_IRQ = 1, MOUSE_IRQ = 12 };

/* Status bits */
enum { OUTPUT_FULL = 0x01, INPUT_FULL = 0x02, FROM_MOUSE = 0x20 };

/* Controller commands */
enum {
    READ_SETTINGS = 0x20,
    WRITE_SETTINGS = 0x60,
    MOUSE_OFF = 0xa7,
    MOUSE_ON = 0xa8,
    KEYBOARD_OFF = 0xad,
    KEYBOARD_ON = 0xae,
    TO_MOUSE = 0xd4,            /* Sends the next data byte to the mouse. */
};

/* Settings bits */
enum {
    KEYBOARD_INTERRUPT = 0x01,
    MOUSE_INTERRUPT = 0x02,
    KEYBOARD_CLOCK_OFF = 0x10,
    MOUSE_CLOCK_OFF = 0x20,
    CLASSIC_SCAN_CODES = 0x40,
};

/* Device commands. A device answers each with ACKNOWLEDGED. */
enum {
    GET_TYPE = 0xf2,
    SET_SAMPLE_RATE = 0xf3,
    START_REPORTING = 0xf4,
    USE_DEFAULTS = 0xf6,
    ACKNOWLEDGED = 0xfa,
};

enum { TYPE_WHEEL_MOUSE = 3 };

/* Both devices share one data port, so either interrupt handles both. */
static void ps2_interrupt(void)
{
    uint8_t status;

    while ((status = inb(STATUS)) & OUTPUT_FULL) {
        uint8_t byte = inb(DATA);
        if (status & FROM_MOUSE)
            mouse_receive(byte);
        else
            keyboard_receive(byte);
    }
}

/* The controller is slow: wait until it can take another byte. */
static void send(uint16_t port, uint8_t value)
{
    for (int i = 0; i < 100000 && (inb(STATUS) & INPUT_FULL); i++)
        ;
    outb(port, value);
}

static uint8_t receive(void)
{
    for (int i = 0; i < 100000 && !(inb(STATUS) & OUTPUT_FULL); i++)
        ;
    return inb(DATA);
}

static bool command_mouse(uint8_t command)
{
    send(COMMAND, TO_MOUSE);
    send(DATA, command);
    return receive() == ACKNOWLEDGED;
}

/* A mouse with a wheel acts as if it had none until it gets this sequence of
 * sample rates. Then it reports a different type. */
static void enable_wheel(void)
{
    static const uint8_t rates[] = { 200, 100, 80 };

    for (int i = 0; i < 3; i++)
        if (!command_mouse(SET_SAMPLE_RATE) || !command_mouse(rates[i]))
            return;
    if (command_mouse(GET_TYPE) && receive() == TYPE_WHEEL_MOUSE)
        mouse_has_wheel();
}

void ps2_init(void)
{
    if (inb(STATUS) == 0xff)
        return;                 /* Nothing answers at this port. */

    /* Neither device may send anything during setup. */
    send(COMMAND, KEYBOARD_OFF);
    send(COMMAND, MOUSE_OFF);
    for (int i = 0; i < 100 && (inb(STATUS) & OUTPUT_FULL); i++)
        inb(DATA);

    send(COMMAND, READ_SETTINGS);
    uint8_t settings = receive();
    settings |= KEYBOARD_INTERRUPT | MOUSE_INTERRUPT | CLASSIC_SCAN_CODES;
    settings &= ~(KEYBOARD_CLOCK_OFF | MOUSE_CLOCK_OFF);
    send(COMMAND, WRITE_SETTINGS);
    send(DATA, settings);

    send(COMMAND, MOUSE_ON);
    bool mouse = command_mouse(USE_DEFAULTS);
    if (mouse) {
        enable_wheel();
        mouse = command_mouse(START_REPORTING);
    }

    send(COMMAND, KEYBOARD_ON);
    send(DATA, START_REPORTING);
    receive();

    irq_connect(KEYBOARD_IRQ, ps2_interrupt);
    if (mouse)
        irq_connect(MOUSE_IRQ, ps2_interrupt);
}
