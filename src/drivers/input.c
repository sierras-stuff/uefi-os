#include "cpu/cpu.h"
#include "drivers/input.h"
#include "drivers/serial.h"
#include "platform/apic.h"

enum { QUEUE_SIZE = 256 };      /* A power of two. */
enum { PATIENCE_MS = 500 };

volatile bool input_interrupted;
volatile int64_t input_takes_control_c;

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

/* Whether Ctrl-C goes in the queue. If the last one is still there after a while, the task that
 * should read it hangs, and this one has to stop that task. */
static bool control_c_is_character(void)
{
    static unsigned place;      /* of the last one in the queue */
    static uint64_t typed;      /* when that was */

    if (!input_takes_control_c || input_full())
        return false;
    /* It is still there if TAIL has not passed it. */
    if (place - tail < head - tail && queue[place % QUEUE_SIZE] == CONTROL_C)
        return uptime_ms() - typed < PATIENCE_MS;
    place = head;
    typed = uptime_ms();
    return true;
}

void input_put(char c)
{
    if (c == CONTROL_C && !control_c_is_character())
        input_interrupted = true;
    else if (!input_full())
        queue[head++ % QUEUE_SIZE] = c;
}

char input_take(void)
{
    interrupts_off();
    char c = queue[tail++ % QUEUE_SIZE];

    /* There is room now for input that the serial port may be holding back. */
    serial_receive();
    interrupts_on();
    return c;
}
