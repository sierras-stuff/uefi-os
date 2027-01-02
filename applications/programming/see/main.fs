\ SEE shows how a word is defined, as text that would define it again. It runs in a process of its own, which has a copy of
\ all words.

\ It uses the tables of the assembler.
default-words system-words internals asm-words internals
part see-words

include applications/programming/see/definitions.fs
include applications/programming/see/machine-code.fs
include applications/programming/see/see.fs
