/* GCC may emit calls to these even in freestanding code. */
#include <stddef.h>
#include <stdint.h>

void *memcpy(void *restrict dest, const void *restrict src, size_t n)
{
    void *d = dest;
    __asm__ volatile("rep movsb" : "+D"(d), "+S"(src), "+c"(n) : : "memory");
    return dest;
}

void *memset(void *dest, int value, size_t n)
{
    void *d = dest;
    __asm__ volatile("rep stosb" : "+D"(d), "+c"(n) : "a"(value) : "memory");
    return dest;
}

void *memmove(void *dest, const void *src, size_t n)
{
    volatile uint8_t *d = dest;     /* volatile: GCC must not turn the loop */
    const uint8_t *s = src;         /* back into a call to memmove. */

    /* Copying forwards is safe unless dest starts inside src. */
    if ((uintptr_t)dest - (uintptr_t)src >= n)
        return memcpy(dest, src, n);
    while (n--)
        d[n] = s[n];
    return dest;
}

int memcmp(const void *a, const void *b, size_t n)
{
    const uint8_t *x = a, *y = b;

    for (size_t i = 0; i < n; i++)
        if (x[i] != y[i])
            return x[i] - y[i];
    return 0;
}

size_t strlen(const char *text)
{
    size_t length = 0;

    while (text[length])
        length++;
    return length;
}
