#ifndef FORTH_H
#define FORTH_H

#include "boot/boot.h"

/* Runs the interactive Forth system, which is the OS's user interface. */
_Noreturn void forth_start(const struct boot_info *info);

#endif
