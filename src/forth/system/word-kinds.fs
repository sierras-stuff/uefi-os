\ What kind of word something is, for the assembler, SEE and FORGET. That depends on the machine
\ code that runs for it. words/interpreter.asm has one piece of code for each kind.

create kinds                             \ see/definitions.fs has names for these numbers, from 1
  kernel' run_user ,       kernel' run_definition ,  kernel' run_constant ,
  kernel' run_created ,    0 ( see RUN-DOES ) ,       kernel' run_c ,
  kernel' run_wordlist ,   kernel' run_offset ,      kernel' run_part ,
  kernel' run_table ,      kernel' run_procedure ,   kernel' run_function ,
  kernel' run_test ,
here kinds - 8 / constant kind-count
: word-kind ( xt -- n ) \ 0 if it is built in, and written in assembly
  >code @ { code-address }
  kind-count 0 do kinds i cells + @ code-address = if i 1+ exit then loop 0 ;

: machine-code ( xt -- address ) \ of a word that is written in assembly
  dup >code @  dup [kernel'] run_user = if drop >body @ else nip then ;
: code-of ( xt -- address length ) \ for example for DUMP
  dup word-kind 2 < 0= abort" that word is not written in assembly"
  dup machine-code swap >does @ ;

2 function: find-word find               \ name length -- xt | 0

\ Gives the assembler the value of a constant, the offset of a part of a structure, the address of
\ a variable, or the address of machine code.
 8 constant code-flag                    \ other machine code can call the word
: word-value ( name length -- n true | false )
  find-word dup 0= if exit then
  dup word-flags code-flag and if machine-code true exit then
  dup word-kind case
    3 of >body @ true endof
    8 of >body @ true endof
    4 of >body true endof
    2drop false 0
  endcase ;
\ Finds a word that machine code can run with (CALL-FORTH), the address of code that runs the
\ word in rdi.
: find-callable ( name length -- xt | 0 )
  find-word dup if dup word-flags 2 and if drop 0 then then ;
kernel' call_forth constant (call-forth)

export word-kind code-of word-value find-callable (call-forth)
