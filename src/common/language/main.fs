\ The basic words that are not in the kernel. Some of these files are written in assembly, so the
\ assembler is loaded in between. It is the only library that the system needs itself. Afterwards this goes on with its own part of the dictionary, which
\ wordlists.fs has begun in the kernel.

default-words system-words internals
include common/language/functions.fs
include common/language/word-kinds.fs
include common/language/names.fs

include libraries/assembler/main.fs

default-words system-words internals
include common/language/code-words.fs
include common/language/show-words.fs
