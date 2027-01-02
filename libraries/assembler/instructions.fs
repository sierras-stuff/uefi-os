\ The assembler, part 3: all the instructions, and how each kind is written.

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
: common-size { a b | one other -- size }
  a o-size @ to one  b o-size @ to other
  one 0= if other exit then
  other 0= b number? or if one exit then
  one other <> abort" the operands have different sizes" one ;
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

: modrm, { bits | base mode -- } \ BITS are those of the register
  rm register? if $c0 bits or rm o-reg @ 7 and or asm, exit then
  rm o-base @ 0< if
    rm o-index @ 0< if
      rm o-label @ 0< rm o-disp @ fits32 and if
        bits 4 or asm, 5 sib, disp32,
      else bits 5 or asm, rm o-label @ rm o-disp @ rip-field then
    else bits 4 or asm, 5 sib, disp32, then exit
  then
  rm o-base @ 7 and to base             \ 5 without a number means no base
  rm o-disp @ 0= base 5 <> and if 0 else
  rm o-disp @ fits8 if $40 else $80 then then to mode
  rm o-index @ 0<  base 4 <> and if mode bits or base or asm, else
    mode bits or 4 or asm, base sib, then
  mode $40 = if rm o-disp @ asm, then  mode $80 = if disp32, then ;

: encode { op-code register op -- }
  op to rm  op-code  register 3 rshift 4 * rm-rex or  opcode,
  register 7 and 8 * modrm, ;

\ The lowest bit of many opcodes tells 8 bits from the other sizes.
: sized ( opcode -- opcode ) osize @ 1 > if 1+ then ;

\ Checks that a number fits, and makes it signed. The CPU extends 32 bits to 64.
: fit-number { n size | limit -- n }
  size 8 = if n fits32 0= abort" the number is too big" n exit then
  1 size 8 * lshift to limit
  n limit 2/ negate limit within 0= abort" the number is too big"
  n limit 2/ >= if n limit - else n then ;
: number ( op -- n )
  dup o-label @ 0< 0= abort" get the address of a label with lea, as in lea rax, [.name]"
  o-disp @ ;
: immediate-number ( op -- n ) number osize @ fit-number ;
: immediate, ( n -- ) osize @ 4 min asm-number, ;
: byte-number ( op -- n ) number 1 fit-number ;

\ ---- Instructions. The words that write them get a parameter from the list.

false value for-first?                   \ whether the word has to run on the first processor
variable mnemonics  0 mnemonics !
variable writer
: written-by ( "name" -- ) ' writer ! ;
structure                                \ the value of a name in the list
  cell: ins-parameter
  cell: ins-writer
drop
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

: write-arithmetic { n | operand -- }
  2 need match-size
  op2 number? if
    op1 place? must
    op2 immediate-number to operand
    operand fits8 osize @ 1 > and if $83 n op1 encode operand asm, else
      $80 sized n op1 encode operand immediate, then
  else n 8 * dup 2 + encode-pair then ;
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
  op1 o-size @ 16 =  op2 o-size @ 16 = or if true to for-first? then    \ a control register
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

: write-int ( opcode -- ) 1 need  op1 number? must  asm, op1 byte-number asm, ;
written-by write-int  $cd ins int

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
