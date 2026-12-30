/* PS/2 mouse. It sends three bytes whenever it moves or a button changes:
 * flags and buttons, horizontal movement, and vertical movement. Mice with a
 * wheel add a fourth byte for it. */
#include <stdbool.h>

#include "cpu/cpu.h"
#include "drivers/mouse.h"

enum {
    BUTTONS = 0x07,
    FIRST_BYTE = 0x08,          /* Always set in the first byte. */
    X_NEGATIVE = 0x10,
    Y_NEGATIVE = 0x20,
    TOO_FAR = 0xc0,             /* The movement did not fit. */
};

static struct mouse state;
static int32_t max_x, max_y;
static int32_t wheel;
static uint8_t packet[4];
static unsigned received, packet_size = 3;

void mouse_init(uint32_t width, uint32_t height)
{
    max_x = width ? width - 1 : 0;
    max_y = height ? height - 1 : 0;
    state.x = width / 2;
    state.y = height / 2;
}

struct mouse mouse_state(void)
{
    interrupts_off();           /* So that x and y belong together. */
    struct mouse copy = state;
    interrupts_on();
    return copy;
}

int32_t mouse_wheel(void)
{
    interrupts_off();
    int32_t turned = wheel;
    wheel = 0;
    interrupts_on();
    return turned;
}

void mouse_has_wheel(void)
{
    packet_size = 4;
}

static int32_t clamp(int32_t value, int32_t max)
{
    return value < 0 ? 0 : value > max ? max : value;
}

void mouse_receive(uint8_t byte)
{
    /* Skip bytes until one can be the start, in case some were lost. */
    if (received == 0 && !(byte & FIRST_BYTE))
        return;
    packet[received++] = byte;
    if (received < packet_size)
        return;
    received = 0;

    state.buttons = packet[0] & BUTTONS;
    if (packet_size == 4)
        wheel += (int8_t)packet[3];
    if (packet[0] & TOO_FAR)
        return;
    int32_t dx = packet[1] - (packet[0] & X_NEGATIVE ? 256 : 0);
    int32_t dy = packet[2] - (packet[0] & Y_NEGATIVE ? 256 : 0);
    state.x = clamp(state.x + dx, max_x);
    state.y = clamp(state.y - dy, max_y);   /* The mouse counts upwards. */
}
