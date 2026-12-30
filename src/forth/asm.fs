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

wordlist asm-words

\ ---- Lists of names, each with a value. The assembler does not put its names
\ in the dictionary. A node has a link, the value and the counted name.

: add-name ( value name length list -- )
  align here >r  dup @ ,  r> swap !
  rot ,  here over 1+ allot place-text  align ;

: find-name ( name length list -- value true | false )
  @ begin dup while
    >r 2dup r@ 2 cells + count text= if 2drop r> cell+ @ true exit then
    r> @
  repeat nip nip ;

\ Registers have their size in bytes in bits 8 and up, and their number below.
variable registers  0 registers !
: registers: ( first-value count "names" -- )
  over + swap do i parse-name registers add-name loop ;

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
  dup [char] a [char] z 1+ within  over [char] A [char] Z 1+ within or
  over [char] 0 [char] 9 1+ within or  over [char] _ = or  swap [char] . = or ;
: label-name? ( name length -- flag )
  dup 2 < if 2drop false exit then
  over c@ [char] . <> if 2drop false exit then
  over + swap do i c@ label-char? 0= if false unloop exit then loop true ;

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
create fixups max-fixups 4 * cells allot      \ field, end, label, offset
variable fixup-count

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
    fixup-count @ 4 * cells fixups +
    rip-at @ over !  code-length @ over cell+ !
    rip-label @ over 2 cells + !  rip-target @ swap 3 cells + !
    1 fixup-count +!
  then -1 rip-at ! ;
: resolve-labels ( -- )
  label-count @ 0 ?do
    i label-position @ 0< if
      i label-name count s" is not defined" error-about then
  loop
  fixup-count @ 0 ?do
    i 4 * cells fixups +
    dup 2 cells + @ label-position @  over 3 cells + @ +  over cell+ @ -
    swap @ fill-field
  loop ;

\ ---- Reading the source, which SOURCE and >IN describe

: peek ( -- char | 0 ) \ 0 at the end
  source >in @ > if >in @ + c@ else drop 0 then ;
: skip-blanks ( -- ) \ but not the end of the line
  begin peek dup 1 33 within swap 10 <> and while 1 >in +! repeat ;
: next? ( char -- flag ) \ skips the character if it comes next
  skip-blanks peek = dup if 1 >in +! then ;

: delimiter? ( char -- flag )
  dup 33 <  over [char] , = or  over [char] [ = or
  over [char] ] = or  swap [char] ; = or ;
: chunk ( -- text length ) \ up to a delimiter. Does not move past it.
  source >in @ - swap >in @ + swap               \ the rest of the source
  dup 3 >= if over c@ ''' = if over 2 + c@ ''' = if drop 3 exit then then then
  0 begin 2dup > while
    2 pick over + c@ delimiter? if nip exit then 1+
  repeat nip ;

\ ---- Operands

0 constant k-none  1 constant k-register  2 constant k-number  3 constant k-label
4 constant k-memory

create op1 8 cells allot  create op2 8 cells allot  create op3 8 cells allot
: o-kind ;
: o-size  1 cells + ;      \ 0 if it is not known
: o-reg   2 cells + ;
: o-base  3 cells + ;      \ of an address. -1 for none
: o-index 4 cells + ;      \ the same
: o-scale 5 cells + ;
: o-disp  6 cells + ;      \ or the number itself
: o-label 7 cells + ;      \ -1 for none
: clear-operand ( op -- )
  dup 8 cells erase  -1 over o-reg !  -1 over o-base !  -1 over o-index !
  1 over o-scale !  -1 swap o-label ! ;

0 value cur                             \ the operand being read
variable sign  variable terms  variable in-brackets
variable jumping                        \ whether to accept words in Forth

: resolve ( name length -- value kind | 0 )
  2dup label-name? if find-label k-label exit then
  2dup registers find-name if nip nip k-register exit then
  2dup word-value if nip nip k-number exit then
  jumping @ in-brackets @ 0= and if
    2dup find-callable ?dup if nip nip word-label k-label exit then
  then
  text>n if k-number else 0 then ;

\ Names in Forth can contain operators. So try the longest text first, and then
\ what comes before the last operator in it.
: operator? ( char -- flag )
  dup [char] + =  over [char] - = or  swap [char] * = or ;
: shorten ( text length -- text length )
  begin 1- dup 0> while 2dup + c@ operator? if exit then repeat ;
: read-term ( -- value kind )
  skip-blanks chunk dup 0= abort" an operand is missing"
  begin
    2dup resolve ?dup if 2swap nip >in +!  1 terms +!  exit then
    shorten dup 0=
  until 2drop chunk s" cannot be used as an operand" error-about ;

: add-register ( register scale -- )
  sign @ 0< abort" a register cannot be subtracted"
  in-brackets @ 0= if drop cur o-reg ! exit then
  over 8 rshift 8 <> abort" an address needs 64-bit registers"
  swap 255 and swap
  dup 1 = cur o-base @ 0< and if drop cur o-base ! exit then
  cur o-index @ 0< 0= abort" there are too many registers in this address"
  dup 1 = over 2 = or over 4 = or over 8 = or 0=
  abort" a register can only be multiplied by 1, 2, 4 or 8"
  cur o-scale ! cur o-index ! ;

: product ( -- )
  read-term case
    k-register of
      1 [char] * next? if
        drop read-term k-number <> abort" a register needs a number as factor"
      then add-register
    endof
    k-label of
      sign @ 0< cur o-label @ 0< 0= or abort" labels can only be added once"
      cur o-label !
    endof
    drop
    begin [char] * next? while
      read-term dup k-label = abort" a label cannot be multiplied"
      k-register = if swap add-register exit then
      *
    repeat
    sign @ * cur o-disp +!  0             \ for ENDCASE to drop
  endcase ;

: expression ( -- )
  1 sign !  0 terms !
  begin
    product
    [char] + next? if 1 sign ! true else
    [char] - next? if -1 sign ! true else false then then
  0= until ;

: read-size ( -- size | 0 )
  skip-blanks chunk 2dup sizes find-name if -rot nip >in +! else 2drop 0 then ;

: check-index ( -- ) \ RSP cannot be an index, but the order may not matter
  cur o-index @ 4 <> if exit then
  cur o-scale @ 1 <> cur o-base @ 4 = or abort" rsp cannot be multiplied"
  cur o-base @ cur o-index !  4 cur o-base ! ;

: operand ( op -- )
  to cur  read-size cur o-size !
  [char] [ next? dup in-brackets ! if
    expression
    [char] ] next? 0= abort" a ] is missing"
    check-index
    cur o-label @ 0< 0=  cur o-base @ cur o-index @ and 0< 0= and
    abort" an address cannot have both a label and a register"
    k-memory
  else
    expression
    cur o-reg @ 0< if k-number else
      terms @ 1 <> abort" an address has to be in [ ]"
      cur o-size @ abort" only memory and numbers can be given a size"
      cur o-reg @ dup 8 rshift cur o-size !  255 and cur o-reg !  k-register
    then
  then cur o-kind ! ;

: clear-operands ( -- ) op1 clear-operand op2 clear-operand op3 clear-operand ;
: operands ( -- n )
  clear-operands
  op1 operand  [char] , next? 0= if 1 exit then
  op2 operand  [char] , next? 0= if 2 exit then
  op3 operand  3 ;
: need ( n -- ) operands <> abort" wrong number of operands" ;

: register? ( op -- flag ) o-kind @ k-register = ;
: memory?   ( op -- flag ) o-kind @ k-memory = ;
: number?   ( op -- flag ) o-kind @ k-number = ;
: must      ( flag -- ) 0= abort" this instruction does not take these operands" ;
: place?    ( op -- flag ) dup register? swap memory? or ;

\ ---- Writing instructions

variable osize                          \ operand size of the instruction
variable prefix                         \ a byte that some opcodes start with

: use-size ( size -- )
  dup 0= abort" say byte, word, dword or qword to give the size"
  dup 8 > abort" control registers only work with mov"
  osize ! ;
: use-large-size ( size -- ) dup 1 = abort" there is no 8-bit form of this"
  use-size ;
\ Two operands of the same size. That of a number counts only if nothing else
\ gives one.
: common-size ( a b -- size )
  dup number? if o-size @ swap o-size @ ?dup if nip then exit then
  o-size @ swap o-size @
  dup 0= if drop exit then  over 0= if nip exit then
  2dup <> abort" the operands have different sizes" drop ;
: match-size ( -- ) op1 op2 common-size use-size ;

\ SPL, BPL, SIL and DIL exist only in instructions with a REX prefix.
: needs-rex? ( op -- flag )
  dup register?  over o-size @ 1 = and  swap o-reg @ 4 8 within and ;

: opcode, ( opcode rex-bits -- )
  osize @ 2 = if $66 asm, then
  prefix @ ?dup if asm, then
  osize @ 8 = if 8 or then
  op1 needs-rex? op2 needs-rex? or if $40 or then
  ?dup if $40 or asm, then
  dup 8 rshift ?dup if asm, then asm, ;

\ An opcode with a register number in its last three bits.
: encode-short ( opcode register -- )
  dup 7 and rot + swap 3 rshift opcode, ;

0 value rm                              \ a register or an address in memory
: rm-rex ( -- bits )
  rm register? if rm o-reg @ 3 rshift exit then
  rm o-base @ 0 max 3 rshift  rm o-index @ 0 max 3 rshift 2* or ;
: sib, ( base -- )
  rm o-index @ dup 0< if drop 4 then 7 and 8 * or
  rm o-scale @ dup 8 = if drop 3 else 2/ then 6 lshift or asm, ;
: disp32, ( -- )
  rm o-disp @ dup fits32 0= abort" the number in this address is too big"
  4 asm-number, ;

: modrm, ( register-bits -- )
  rm register? if $c0 or rm o-reg @ 7 and or asm, exit then
  rm o-base @ 0< if
    rm o-index @ 0< if
      rm o-label @ 0< rm o-disp @ fits32 and if
        4 or asm, 5 sib, disp32,
      else 5 or asm, rm o-label @ rm o-disp @ rip-field then
    else 4 or asm, 5 sib, disp32, then exit
  then
  rm o-base @ 7 and                     \ 5 without a number means no base
  rm o-disp @ 0= over 5 <> and if 0 else
  rm o-disp @ fits8 if $40 else $80 then then   \ bits base mode
  rot over or                                   \ base mode bits
  rm o-index @ 0<  3 pick 4 <> and if 2 pick or asm, else
    4 or asm, over sib, then
  nip case $40 of rm o-disp @ asm, endof $80 of disp32, endof endcase ;

: encode ( opcode register op -- )
  to rm  dup 3 rshift 4 * rm-rex or  rot swap opcode,  7 and 8 * modrm, ;

\ The lowest bit of many opcodes tells 8 bits from the other sizes.
: sized ( opcode -- opcode ) osize @ 1 > if 1+ then ;

\ Checks that a number fits, and makes it signed. The CPU extends 32 bits to 64.
: fit-number ( n size -- n )
  dup 8 = if drop dup fits32 else
    8 * 1 swap lshift                                     \ n limit
    2dup 2/ negate >=  over 3 pick > and >r               \ within range?
    2dup 2/ >= if - else drop then r>
  then 0= abort" the number is too big" ;
: number ( op -- n )
  dup o-label @ 0< 0= abort" get the address of a label with lea, as in lea rax, [.name]"
  o-disp @ ;
: immediate-number ( op -- n ) number osize @ fit-number ;
: immediate, ( n -- ) osize @ 4 min asm-number, ;
: byte-number ( op -- n ) number 1 fit-number ;

\ ---- Instructions. The words that write them get a parameter from the list.

variable mnemonics  0 mnemonics !
variable writer
: written-by ( "name" -- ) ' writer ! ;
: ins ( parameter "name" -- )
  align here swap , writer @ ,  parse-name mnemonics add-name ;

: write-plain ( bytes -- ) \ up to three, without operands
  dup 16 rshift ?dup if asm, then  dup 8 rshift 255 and
  over 255 > if asm, else drop then  asm, ;
written-by write-plain
$c3 ins ret      $90 ins nop      $f390 ins pause  $f4 ins hlt
$fa ins cli      $fb ins sti      $fc ins cld      $fd ins std
$f8 ins clc      $f9 ins stc      $f5 ins cmc      $cc ins int3
$0f0b ins ud2    $c9 ins leave    $9c ins pushfq   $9d ins popfq
$6698 ins cbw    $98 ins cwde     $4898 ins cdqe
$6699 ins cwd    $99 ins cdq      $4899 ins cqo
$0fa2 ins cpuid  $0f31 ins rdtsc  $0f01f9 ins rdtscp
$0f32 ins rdmsr  $0f30 ins wrmsr  $0f09 ins wbinvd
$0faee8 ins lfence  $0faef0 ins mfence  $0faef8 ins sfence
$a4 ins movsb  $66a5 ins movsw  $a5 ins movsd  $48a5 ins movsq
$a6 ins cmpsb  $66a7 ins cmpsw  $a7 ins cmpsd  $48a7 ins cmpsq
$aa ins stosb  $66ab ins stosw  $ab ins stosd  $48ab ins stosq
$ac ins lodsb  $66ad ins lodsw  $ad ins lodsd  $48ad ins lodsq
$ae ins scasb  $66af ins scasw  $af ins scasd  $48af ins scasq
\ These go in front of another instruction.
$f3 ins rep  $f3 ins repe  $f3 ins repz  $f2 ins repne  $f2 ins repnz
$f0 ins lock

\ Either way round, but only one operand can be in memory.
: encode-pair ( opcode-to-place opcode-to-register -- )
  op2 register? if drop op1 place? must  sized op2 o-reg @ op1 encode exit then
  nip op1 register? op2 memory? and must  sized op1 o-reg @ op2 encode ;

: write-arithmetic ( n -- )
  2 need match-size
  op2 number? if
    op1 place? must
    op2 immediate-number                                  \ n number
    dup fits8 osize @ 1 > and if swap $83 swap op1 encode asm, else
      swap $80 sized swap op1 encode immediate, then
  else 8 * dup 2 + encode-pair then ;
written-by write-arithmetic
0 ins add  1 ins or  2 ins adc  3 ins sbb  4 ins and  5 ins sub  6 ins xor
7 ins cmp

: write-test ( 0 -- )
  2 need match-size
  op2 number? if
    op1 place? must
    op2 immediate-number  $f6 sized rot op1 encode immediate,
  else drop $84 $84 encode-pair then ;
written-by write-test  0 ins test

: write-xchg ( opcode -- ) 2 need match-size dup encode-pair ;
written-by write-xchg  $86 ins xchg

\ Place, register
: write-exchange ( opcode -- )
  2 need match-size  op1 place? op2 register? and must
  sized op2 o-reg @ op1 encode ;
written-by write-exchange  $0fb0 ins cmpxchg  $0fc0 ins xadd

: mov-to-register ( n -- ) \ in the shortest way
  osize @ 8 = if
    dup 0 $100000000 within if 4 osize ! else
    dup fits32 if $c7 0 op1 encode immediate, exit then then
  else osize @ fit-number then
  osize @ 1 = if $b0 else $b8 then op1 o-reg @ encode-short
  osize @ asm-number, ;
: write-mov ( 0 -- )
  drop 2 need
  op1 o-size @ 16 = if
    op2 register? op2 o-size @ 8 = and must
    4 osize !  $0f22 op1 o-reg @ op2 encode exit then
  op2 o-size @ 16 = if
    op1 register? op1 o-size @ 8 = and must
    4 osize !  $0f20 op2 o-reg @ op1 encode exit then
  match-size
  op2 number? if
    op1 register? if op2 number mov-to-register exit then
    op1 memory? must
    op2 immediate-number  $c6 sized 0 op1 encode immediate,
  else $88 $8a encode-pair then ;
written-by write-mov  0 ins mov

: write-extend ( opcode -- )
  2 need  op1 register? op2 place? and must
  op2 o-size @ dup 0= abort" say byte or word to give the size"
  dup 2 > abort" only 8 and 16 bits can be extended; for 32, use mov or movsxd"
  op1 o-size @ over > must
  op1 o-size @ use-size
  1- +  op1 o-reg @ op2 encode ;
written-by write-extend  $0fb6 ins movzx  $0fbe ins movsx

: write-movsxd ( opcode -- )
  2 need  op1 register? op1 o-size @ 8 = and  op2 place? and
  op2 o-size @ dup 4 = swap 0= or and must
  8 osize !  op1 o-reg @ op2 encode ;
written-by write-movsxd  $63 ins movsxd

: write-lea ( opcode -- )
  2 need  op1 register? op2 memory? and must
  op1 o-size @ use-large-size  op1 o-reg @ op2 encode ;
written-by write-lea  $8d ins lea

\ The parameter is an opcode and the number that tells its variants apart.
: write-single ( opcode<<8|variant -- )
  1 need  op1 place? must  op1 o-size @ use-size
  dup 8 rshift sized swap 255 and op1 encode ;
written-by write-single
$f602 ins not  $f603 ins neg  $f604 ins mul  $f606 ins div  $f607 ins idiv
$fe00 ins inc  $fe01 ins dec

: imul-number ( from by -- )
  immediate-number swap over fits8 if
    $6b op1 o-reg @ rot encode asm, else
    $69 op1 o-reg @ rot encode immediate, then ;
: write-imul ( 0 -- )
  drop operands dup 1 = if
    drop op1 place? must  op1 o-size @ use-size  $f6 sized 5 op1 encode exit then
  op1 register? must
  2 = if
    op1 op2 common-size use-large-size
    op2 number? if op1 op2 imul-number else
      $0faf op1 o-reg @ op2 encode then
  else
    op1 op2 common-size use-large-size
    op2 place? op3 number? and must  op2 op3 imul-number
  then ;
written-by write-imul  0 ins imul

: write-shift ( variant -- )
  2 need  op1 place? must  op1 o-size @ use-size
  op2 number? if
    op2 byte-number 255 and
    dup 1 = if drop $d0 sized swap op1 encode exit then
    swap $c0 sized swap op1 encode asm, exit
  then
  op2 register? op2 o-size @ 1 = and op2 o-reg @ 1 = and
  0= abort" shift by a number or by cl"
  $d2 sized swap op1 encode ;
written-by write-shift
0 ins rol  1 ins ror  2 ins rcl  3 ins rcr  4 ins shl  4 ins sal  5 ins shr
7 ins sar

: write-bit-test ( opcode<<8|variant -- )
  2 need  op1 op2 common-size use-large-size  op1 place? must
  op2 register? if 8 rshift op2 o-reg @ op1 encode exit then
  op2 number? must  op2 byte-number swap
  $0fba swap 255 and op1 encode asm, ;
written-by write-bit-test
$0fa304 ins bt  $0fab05 ins bts  $0fb306 ins btr  $0fbb07 ins btc

: write-to-register ( prefix<<16|opcode -- )
  2 need  op1 op2 common-size use-large-size
  op1 register? op2 place? and must
  dup 16 rshift prefix !  $ffff and op1 o-reg @ op2 encode ;
written-by write-to-register
$0fbc ins bsf  $0fbd ins bsr  $f30fb8 ins popcnt  $f30fbc ins tzcnt
$f30fbd ins lzcnt

: write-bswap ( opcode -- )
  1 need  op1 register? op1 o-size @ 4 >= and must
  op1 o-size @ use-size  op1 o-reg @ encode-short ;
written-by write-bswap  $0fc8 ins bswap

\ Operands that always have 64 bits, without saying so in the instruction.
: need-target ( -- ) \ where to jump
  true jumping ! 1 need
  op1 o-label @ dup 0< if drop exit then
  label-word @ 0<> terms @ 1 <> and abort" nothing can be added to a word" ;
: check-64 ( -- )
  op1 o-size @ dup 0= swap 8 = or 0= abort" this needs a 64-bit operand"
  4 osize ! ;
: write-push ( 0 -- )
  drop 1 need
  op1 number? if
    op1 number dup fits32 0= abort" the number is too big; put it in a register"
    dup fits8 if $6a asm, asm, else $68 asm, 4 asm-number, then exit then
  check-64
  op1 register? if $50 op1 o-reg @ encode-short else $ff 6 op1 encode then ;
written-by write-push  0 ins push
: write-pop ( 0 -- )
  drop 1 need  op1 place? must  check-64
  op1 register? if $58 op1 o-reg @ encode-short else $8f 0 op1 encode then ;
written-by write-pop  0 ins pop

\ Jumps. A jump back is short if possible. The distance of a jump forward is not
\ known yet, so it gets the long form.
: short-distance ( -- distance true | false )
  op1 o-label @ dup 0< if drop false exit then
  label-position @ dup 0< if drop false exit then
  op1 o-disp @ + code-length @ 2 + -  dup fits8 dup 0= if nip then ;
: long-jump ( opcode -- )
  dup 8 rshift ?dup if asm, then asm,  op1 o-label @ op1 o-disp @ rip-field ;
: write-call ( 0 -- )
  drop need-target  op1 number? if $e8 long-jump exit then
  check-64 $ff 2 op1 encode ;
written-by write-call  0 ins call
: write-jmp ( 0 -- )
  drop need-target  op1 number? 0= if check-64 $ff 4 op1 encode exit then
  short-distance if $eb asm, asm, else $e9 long-jump then ;
written-by write-jmp  0 ins jmp
: write-loop ( opcode -- )
  1 need  op1 number? must
  short-distance 0= abort" this can only jump a short way back"
  swap asm, asm, ;
written-by write-loop  $e2 ins loop  $e1 ins loope  $e0 ins loopne

\ Instructions that end in a condition
: write-jump-if ( condition -- )
  need-target  op1 number? must
  short-distance if swap $70 + asm, asm, else $0f80 + long-jump then ;
: write-set-if ( condition -- )
  1 need  op1 place? op1 o-size @ 2 < and must
  1 osize !  $0f90 + 0 op1 encode ;
: write-move-if ( condition -- )
  2 need  op1 op2 common-size use-large-size
  op1 register? op2 place? and must  $0f40 + op1 o-reg @ op2 encode ;

\ Ports
: accumulator? ( op -- flag )
  dup register? over o-reg @ 0= and swap o-size @ 1 5 within and ;
: port, ( opcode port-op -- )
  dup number? if swap sized asm, byte-number asm, exit then
  dup register? over o-size @ 2 = and swap o-reg @ 2 = and
  0= abort" a port is a number or dx"
  8 + sized asm, ;
: size-prefix, ( -- ) osize @ 2 = if $66 asm, then ;
: write-in ( opcode -- )
  2 need  op1 accumulator? must  op1 o-size @ use-size size-prefix, op2 port, ;
written-by write-in   $e4 ins in
: write-out ( opcode -- )
  2 need  op2 accumulator? must  op2 o-size @ use-size size-prefix, op1 port, ;
written-by write-out  $e6 ins out

: write-invlpg ( opcode -- ) 1 need op1 memory? must 4 osize ! 7 op1 encode ;
written-by write-invlpg  $0f01 ins invlpg

\ Data between the instructions
: write-data ( bytes -- )
  begin
    clear-operands op1 operand op1 number? must
    op1 number  over 8 < if over fit-number then  over asm-number,
  [char] , next? 0= until drop ;
written-by write-data  1 ins db  2 ins dw  4 ins dd  8 ins dq

\ Not real instructions: these move a register from and to the stack of Forth,
\ which RBP points to. LEA leaves the flags alone.
: move-stack ( bytes -- ) $48 asm, $8d asm, $6d asm, asm, ;
: move-top ( opcode -- ) \ between the register and [rbp]
  op1 o-reg @ 3 rshift 4 * $48 or asm,  asm,
  op1 o-reg @ 7 and 8 * $45 or asm, 0 asm, ;
: need-64 ( -- ) 1 need  op1 register? op1 o-size @ 8 = and
  0= abort" this needs a 64-bit register" ;
: write-dpop  ( opcode -- ) need-64 move-top 8 move-stack ;
: write-dpush ( opcode -- ) need-64 -8 move-stack move-top ;
written-by write-dpop   $8b ins dpop
written-by write-dpush  $89 ins dpush

\ ---- Putting it together

variable ins-name  variable ins-length
: starts-with ( text length -- flag )
  dup ins-length @ < if ins-name @ over text= else 2drop false then ;
: condition-after ( length -- condition true | false )
  ins-name @ over + ins-length @ rot - conditions find-name ;

: find-instruction ( name length -- parameter xt )
  2dup ins-length ! ins-name !
  2dup mnemonics find-name if nip nip dup @ swap cell+ @ exit then
  s" j" starts-with if 1 condition-after if
    nip nip ['] write-jump-if exit then then
  s" set" starts-with if 3 condition-after if
    nip nip ['] write-set-if exit then then
  s" cmov" starts-with if 4 condition-after if
    nip nip ['] write-move-if exit then then
  2dup + 1- c@ [char] : = if s" is not a label; labels start with a dot"
  else s" is not an instruction" then error-about ;

: write-instruction ( name length -- )
  find-instruction  4 osize !  0 prefix !  false jumping !  execute  finish-rip ;

: assemble-next ( -- done? )
  chunk dup 0= abort" this character does not belong here"
  dup >in +!
  2dup s" end-code" text= if
    2drop word-calls, resolve-labels code-buffer code-length @ finish-code
    \ For FORGET, an address that stays here would count as a use of the word.
    label-words max-labels cells erase  code-buffer max-code erase
    true exit then
  over c@ [char] . = if
    2dup + 1- c@ [char] : <> if s" needs a colon, if it is a label" error-about then
    1- define-label
  else write-instruction then false ;

\ Runs whenever there is source text while a definition is open.
: assemble ( -- )
  alone begin skip-blanks peek dup while
    case
      10 of 1 >in +! endof
      [char] ; of 10 parse 2drop endof
      [char] \ of 10 parse 2drop endof
      [char] ( of [char] ) parse 2drop endof
      assemble-next if drop exit then
    endcase
  repeat drop ;

: code ( "name" -- )
  ['] assemble start-code                \ waits if another task is doing this
  0 code-length !  0 label-count !  0 fixup-count !  -1 rip-at ! ;

public code
