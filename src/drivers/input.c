#include "cpu/cpu.h"
#include "drivers/input.h"
#include "drivers/serial.h"

enum { QUEUE_SIZE = 256 };      /* A power of two. */

volatile bool input_interrupted;

static char queue[QUEUE_SIZE];
static volatile unsigned head, tail;    /* Count up forever. */

bool input_full(void)
{
    return head - tail == QUEUE_SIZE;
}

bool input_ready(void)
{
    return head != tail;
}

void input_put(char c)
{
    if (c == CONTROL_C)
        input_interrupted = true;
    else if (!input_full())
        queue[head++ % QUEUE_SIZE] = c;
}

char input_get(void)
{
    for (;;) {
        interrupts_off();
        if (input_interrupted || input_ready())
            break;
        wait_for_interrupt();
    }

    char c = input_interrupted ? CONTROL_C : queue[tail++ % QUEUE_SIZE];

    /* There is room now for input that the serial port may be holding back. */
    serial_receive();
    interrupts_on();
    return c;
}
