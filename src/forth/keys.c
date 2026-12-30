/* Typed keys and lines. Only one task gets the keys: the one with the interface,
 * which can pass them on, or else the one that runs commands. */
#include "display/console.h"
#include "drivers/input.h"
#include "forth/internal.h"

/* Keys that the task with the interface has passed on */
enum { PASSED_SIZE = 256 };     /* A power of two */
static char passed[PASSED_SIZE];
static unsigned passed_head, passed_tail;   /* Count up forever. */

bool key_available(void)
{
    bool any_passed = passed_head != passed_tail;

    /* Keys that cannot be passed on have to wait, or they would be lost. */
    if (task == ui_task)
        return input_ready() && passed_head - passed_tail < PASSED_SIZE;
    return task == key_task && (any_passed || (!ui_task && input_ready()));
}

static char take_key(void)
{
    if (task != ui_task && passed_head != passed_tail)
        return passed[passed_tail++ % PASSED_SIZE];
    return input_take();
}

/* PASS-KEY ( char -- ) */
WORD(w_pass_key)
{
    char c = pop();

    if (passed_head - passed_tail < PASSED_SIZE)
        passed[passed_head++ % PASSED_SIZE] = c;
}

/* PASSED-KEY ( -- char | 0 ) takes back one that nobody has read. */
WORD(w_passed_key)
{
    push(passed_head != passed_tail
             ? (uint8_t)passed[passed_tail++ % PASSED_SIZE] : 0);
}

/* Lets others run until there is a key, or until this task has to stop. If there
 * is a key, a Ctrl-C for another task is no reason to wait: under ALONE, that
 * task could not react to it. */
static void wait_for_key(void)
{
    while (!key_available() && !stop_running &&
           !(input_interrupted && task == &main_task))
        wait_turn();
}

/* KEY ( -- char ) */
WORD(w_key)
{
    wait_for_key();
    check_interrupted();
    push((uint8_t)take_key());
}

cell read_line(char *line, cell size)
{
    cell length = 0;

    for (;;) {
        console_show_cursor(true);
        wait_for_key();
        console_show_cursor(false);
        check_interrupted();
        char c = take_key();

        if (c == '\n') {
            console_put(' ');
            return length;
        }
        if (c == '\b') {
            if (length) {
                length--;
                console_erase();
            }
        } else if (c == '\t' || (c >= ' ' && c <= '~')) {
            if (c == '\t')
                c = ' ';
            if (length < size) {
                line[length++] = c;
                console_put(c);
            }
        }
    }
}

/* ACCEPT ( address size -- length ) */
WORD(w_accept)
{
    cell size = pop();

    push(read_line((char *)pop(), size));
}
