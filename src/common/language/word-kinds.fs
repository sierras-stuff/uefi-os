\ What kind of word something is, for the assembler, SEE and FORGET. That depends on the machine
\ code that runs for it. words/interpreter.asm has one piece of code for each kind.

0 enum: kind-built-in kind-code kind-forth kind-constant kind-created
5 enum: kind-does kind-c kind-wordlist kind-offset kind-part kind-table
11 enum: kind-procedure kind-function kind-test
create kinds                             \ in this order, from 1
  kernel' run_user ,       kernel' run_definition ,  kernel' run_constant ,
  kernel' run_created ,    0 ( see RUN-DOES ) ,       kernel' run_c ,
  kernel' run_wordlist ,   kernel' run_offset ,      kernel' run_part ,
  kernel' run_table ,      kernel' run_procedure ,   kernel' run_function ,
  kernel' run_test ,
here kinds - 8 / constant kind-count
: code-kind { code-address -- n } \ 0 if it is built in, and written in assembly
  kind-count 0 do kinds i cells + @ code-address = if i 1+ exit then loop 0 ;
: word-kind ( xt -- n ) >code @ code-kind ;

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
    kind-constant of >body @ true endof
    kind-offset   of >body @ true endof
    kind-created  of >body true endof
    2drop false 0
  endcase ;
\ A definition consists of items: a word, and for some words the number, the address or the text
\ that belongs to it.
64 constant operand-flag                 \ of words that use the next cell of a definition
: item-size { item -- n }
  item @ word-flags operand-flag and 0= if 8 exit then
  item @ case
    ['] (s") of item cell+ @ 23 + -8 and endof
    ['] (locals) of item 12 + l@ 23 + -8 and endof      \ see struct locals in locals.c
    drop 16 0
  endcase ;

128 constant first-flag                  \ Only the first processor can run the word.

\ Finds a word that machine code can run with (CALL-FORTH), the address of code that runs the
\ word in rdi.
: find-callable ( name length -- xt | 0 )
  find-word dup if dup word-flags 2 and if drop 0 then then ;
kernel' call_forth constant (call-forth)

export kind-built-in kind-code kind-forth kind-constant kind-created kind-does kind-c
export kind-wordlist kind-offset kind-part kind-table kind-procedure kind-function kind-test
export operand-flag first-flag item-size
export word-kind code-kind code-of word-value find-callable (call-forth)
