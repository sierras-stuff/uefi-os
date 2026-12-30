\ An assembler for x86-64, with the syntax of NASM.
\
\    code square ( n -- n*n )
\      dpop rax
\      imul rax, rax
\      dpush rax
\      ret
\    end-code
\
\ While a definition is open, the interpreter hands all source text to ASSEMBLE
\ instead of looking for Forth words, so that instructions like AND do not
\ clash with them. The code is put together in a buffer. END-CODE copies it to
\ its place in executable memory, whose address, CODE-ORIGIN, is known from the
\ start.

default-words
part asm-words

include assembler/code.fs
include assembler/operands.fs
include assembler/instructions.fs
include assembler/assemble.fs
