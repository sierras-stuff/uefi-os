/* PS/2 keyboard with a US layout. */
#include <stdbool.h>

#include "input.h"
#include "keyboard.h"

enum {
    KEY_ENTER = 0x1c,
    KEY_CONTROL = 0x1d,
    KEY_LEFT_SHIFT = 0x2a,
    KEY_SLASH = 0x35,
    KEY_RIGHT_SHIFT = 0x36,
    KEY_CAPS_LOCK = 0x3a,
    KEY_RELEASED = 0x80,        /* Added to the code of a released key. */
    KEY_EXTENDED = 0xe0,        /* Comes before the codes of newer keys. */
};

/* Characters by scan code. 0x37 and up are the numeric keypad. */
static const char plain[] =
    "\0\0331234567890-=\b\tqwertyuiop[]\n\0asdfghjkl;'`\0\\zxcvbnm,./\0*\0 ";
static const char shifted[] =
    "\0\033!@#$%^&*()_+\b\tQWERTYUIOP{}\n\0ASDFGHJKL:\"~\0|ZXCVBNM<>?\0*\0 ";
static const char keypad[] = "789-456+1230.";
enum { KEYPAD_FIRST = 0x47 };

static bool left_shift, right_shift, control, caps_lock, extended;

void keyboard_receive(uint8_t code)
{
    if (code == KEY_EXTENDED) {
        extended = true;
        return;
    }
    bool is_extended = extended;
    extended = false;

    bool pressed = !(code & KEY_RELEASED);
    code &= ~KEY_RELEASED;

    if (code == KEY_CONTROL) {
        control = pressed;
        return;
    }
    /* Of the other extended keys only these two on the keypad produce a
     * character. The rest, such as the arrows, are ignored. */
    if (is_extended && code != KEY_ENTER && code != KEY_SLASH)
        return;
    if (code == KEY_LEFT_SHIFT)
        left_shift = pressed;
    else if (code == KEY_RIGHT_SHIFT)
        right_shift = pressed;
    else if (code == KEY_CAPS_LOCK && pressed)
        caps_lock = !caps_lock;
    if (!pressed)
        return;

    bool shift = (left_shift || right_shift) && !is_extended;
    char c = 0;
    if (code < sizeof(plain) - 1)
        c = shift ? shifted[code] : plain[code];
    else if (code >= KEYPAD_FIRST &&
             code < KEYPAD_FIRST + sizeof(keypad) - 1)
        c = keypad[code - KEYPAD_FIRST];

    bool letter = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
    if (letter && caps_lock)
        c ^= 0x20;              /* Swaps upper and lower case. */
    if (letter && control)
        c &= 0x1f;
    if (c)
        input_put(c);
}
