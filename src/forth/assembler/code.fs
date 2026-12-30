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
\
\ The other files of this folder continue it.

wordlist asm-words

\ ---- Lists of names, each with a value. The assembler does not put its names
\ in the dictionary. A node has a link, the value and the counted name.

 8 offset: node-value
16 offset: node-name

: add-name ( value name length list -- )
  align here >r  dup @ ,  r> swap !
  rot ,  here over 1+ allot place-text  align ;

: find-name ( name length list -- value true | false )
  @ begin dup while
    >r 2dup r@ node-name count text= if 2drop r> node-value @ true exit then
    r> @
  repeat nip nip ;

\ Registers have their size in bytes in bits 8 and up, and their number below.
variable registers  0 registers !
: registers: ( first-value count "names" -- )
  bounds do i parse-name registers add-name loop ;

$800 16 registers: rax rcx rdx rbx rsp rbp rsi rdi r8 r9 r10 r11 r12 r13 r14 r15
$400 16 registers: eax ecx edx ebx esp ebp esi edi r8d r9d r10d r11d r12d r13d r14d r15d
$200 16 registers: ax cx dx bx sp bp si di r8w r9w r10w r11w r12w r13w r14w r15w
$100 16 registers: al cl dl bl spl bpl sil dil r8b r9b r10b r11b r12b r13b r14b r15b
\ Control registers pretend to have 16 bytes.
$1000 1 registers: cr0
$1002 3 registers: cr2 cr3 cr4
$1008 1 registers: cr8

variable sizes  0 sizes !
1 s" byte" sizes add-name   2 s" word" sizes add-name
4 s" dword" sizes add-name  8 s" qword" sizes add-name

variable conditions  0 conditions !
: condition: ( n "name" -- ) parse-name conditions add-name ;
0 condition: o    1 condition: no
2 condition: b    2 condition: c     2 condition: nae
3 condition: ae   3 condition: nb    3 condition: nc
4 condition: e    4 condition: z     5 condition: ne   5 condition: nz
6 condition: be   6 condition: na    7 condition: a    7 condition: nbe
8 condition: s    9 condition: ns
10 condition: p  10 condition: pe   11 condition: np  11 condition: po
12 condition: l  12 condition: nge  13 condition: ge  13 condition: nl
14 condition: le 14 condition: ng   15 condition: g   15 condition: nle

\ ---- The code so far

16384 constant max-code
create code-buffer max-code allot
variable code-length

: asm, ( byte -- )
  code-length @ max-code >= abort" the code is too long"
  code-buffer code-length @ + c!  1 code-length +! ;
: asm-number, ( n bytes -- ) 0 ?do dup asm, 8 rshift loop drop ;

: fits8  ( n -- flag ) -128 128 within ;
: fits32 ( n -- flag ) $-80000000 $80000000 within ;

\ Labels. The position is -1 until the label is defined.
64 constant max-labels
create label-names max-labels 32 * allot
create label-positions max-labels cells allot
create label-words max-labels cells allot     \ see WORD-LABEL
variable label-count
: label-name ( n -- address ) 32 * label-names + ;
: label-position ( n -- address ) cells label-positions + ;
: label-word ( n -- address ) cells label-words + ;

: new-label ( -- n )
  label-count @ max-labels = abort" there are too many labels"
  label-count @  1 label-count +!
  0 over label-name c!  -1 over label-position !  0 over label-word ! ;

: label-char? ( char -- flag )
  dup capital [char] A [char] Z 1+ within
  over [char] 0 [char] 9 1+ within or  over [char] _ = or  swap [char] . = or ;
: label-name? ( name length -- flag )
  dup 2 < if 2drop false exit then
  over c@ [char] . <> if 2drop false exit then
  bounds do i c@ label-char? 0= if false unloop exit then loop true ;

: find-label ( name length -- n ) \ adds it if it is new
  dup 31 > abort" a label can have up to 31 characters"
  label-count @ 0 ?do
    2dup i label-name count text= if 2drop i unloop exit then
  loop
  new-label dup >r label-name place-text r> ;

: define-label ( name length -- )
  2dup label-name? 0= if
    s" is not a label; use letters, digits, _ and ." error-about then
  2dup find-label label-position dup @ 0< 0= if
    drop s" is already defined" error-about then
  code-length @ swap ! 2drop ;

\ Calling words written in Forth. Each gets a label without a name. After the
\ code, WORD-CALLS, puts instructions there that start the interpreter.
: word-label ( xt -- n )
  label-count @ 0 ?do
    dup i label-word @ = if drop i unloop exit then
  loop
  new-label tuck label-word ! ;
: word-call, ( xt -- )
  $48 asm, $bf asm, 8 asm-number,               \ mov rdi, xt
  $48 asm, $b8 asm, (call-forth) 8 asm-number,  \ mov rax, address
  $ff asm, $e0 asm, ;                           \ jmp rax
: word-calls, ( -- )
  false label-count @ 0 ?do                     \ is there one already?
    i label-word @ ?dup if
      \ Code that does not return must not run into the first.
      swap 0= if $0f asm, $0b asm, then true swap      \ ud2
      code-length @ i label-position !  word-call,
    then
  loop drop ;

\ Distances. The CPU counts from the end of the instruction, which is not known
\ when the 32-bit field is written. RIP-FIELD notes what goes there, and
\ FINISH-RIP takes care of it after the instruction. If the target is a label,
\ that has to wait until END-CODE.
variable rip-at  variable rip-label  variable rip-target
512 constant max-fixups
32 constant fixup-size
create fixups max-fixups fixup-size * allot
variable fixup-count
: fixup ( n -- fixup ) fixup-size * fixups + ;
 0 offset: fixup-field                        \ these two are places in the code
 8 offset: fixup-end
16 offset: fixup-label
24 offset: fixup-offset

: rip-field ( label | -1  offset | address -- )
  rip-target ! rip-label !  code-length @ rip-at !  0 4 asm-number, ;
: fill-field ( distance field -- )
  over fits32 0= abort" that address is too far away; put it in a register"
  code-buffer + l! ;
: finish-rip ( -- )
  rip-at @ 0< if exit then
  rip-label @ 0< if
    rip-target @ code-origin - code-length @ - rip-at @ fill-field
  else
    fixup-count @ max-fixups = abort" there are too many uses of labels"
    fixup-count @ fixup
    rip-at @ over fixup-field !  code-length @ over fixup-end !
    rip-label @ over fixup-label !  rip-target @ swap fixup-offset !
    1 fixup-count +!
  then -1 rip-at ! ;
: resolve-labels ( -- )
  label-count @ 0 ?do
    i label-position @ 0< if
      i label-name count s" is not defined" error-about then
  loop
  fixup-count @ 0 ?do
    i fixup
    dup fixup-label @ label-position @  over fixup-offset @ +  over fixup-end @ -
    swap fixup-field @ fill-field
  loop ;
