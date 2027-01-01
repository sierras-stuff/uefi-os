#ifndef TRANSCRIPT_H
#define TRANSCRIPT_H

#include <stdbool.h>
#include <stdint.h>

/* Recent text output, kept in memory so that a window can show it. */

enum { TRANSCRIPT_COLUMNS = 64, TRANSCRIPT_LINES = 512 };

void transcript_put(char c);
void transcript_erase(void);
void transcript_clear(void);

/* Returns a line, counting back from the newest, which is 0. Lines that do not
 * exist are empty. */
const char *transcript_line(uint64_t age, uint32_t *length);

/* Whether the next line belongs to this one, which was too long. */
bool transcript_continues(uint64_t age);

/* The number of the newest line. Each line has another one, also after everything was cleared. */
uint64_t transcript_newest(void);

/* The number of lines kept, including the one being written. */
uint64_t transcript_count(void);

#endif
