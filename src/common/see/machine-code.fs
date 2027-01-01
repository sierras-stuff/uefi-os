\ SEE, part 2: the disassembler, for words in machine code.

0 value code-start  0 value code-end  0 value code-full-end
0 value at                               \ what to decode next

\ For each byte: 1 if something jumps to it, plus 2 if an instruction starts there
memory: code-map-memory  0 value code-map
: clear-map ( -- )
  code-full-end code-start - 32 + { length }  length code-map-memory need-memory to code-map  code-map length erase ;
: map-at ( address -- address ) code-start - code-map + ;
: mark ( bit address -- ) map-at dup c@ rot or swap c! ;
: label-number ( address -- n )
  0 swap code-start - 1+ 0 do i code-map + c@ 3 = if 1+ then loop ;

\ END-CODE adds these 22 bytes for each word in Forth that the code calls.
: word-call? ( address -- flag )
  dup w@ $bf48 =  over 10 + w@ $b848 = and  over 12 + @ (call-forth) = and
  swap 20 + w@ $e0ff = and ;
: find-end ( -- )
  code-full-end to code-end
  begin code-end 22 - code-start u< 0= if
    code-end 22 - word-call? else false then
  while -22 +to code-end repeat
  code-end code-full-end <> if -2 +to code-end then ;

\ The word whose code or data is at an address
: owns? ( address xt -- flag )
  dup word-kind case
    kind-built-in of code-of drop = endof
    kind-code     of code-of drop = endof
    kind-created  of >body = endof
    drop 2drop false 0
  endcase ;
: owner ( address -- xt | 0 )
  first-word begin dup while 2dup owns? if nip exit then next-word repeat nip ;
\ Names in the kernel: a list of link, address, name and length
: kernel-name { address | name -- text length true | false }
  (kernel-names) to name
  begin name while
    name cell+ @ address = if name 16 + @ name 24 + @ true exit then
    name @ to name
  repeat false ;

: out-space ( -- ) bl out-char ;
: out-number ( n -- )
  dup 0 10000 within over 0< or if
    base @ >r decimal n>text out r> base !
  else out-hex then ;
: out-place ( address -- )
  dup code-start code-end within if
    1 over mark
    dup map-at c@ 3 = if [char] . out-char label-number out-number
    else out-hex then exit
  then
  dup code-end code-full-end within if 2 + @ word-name out exit then
  dup owner ?dup if nip word-name out exit then
  dup kernel-name if out drop exit then
  out-hex ;
: out-immediate ( n -- ) \ which may be an address
  dup 0 10000 within over 0< or if out-number exit then
  dup owner ?dup if nip word-name out exit then
  dup kernel-name if out drop else out-hex then ;

: nth-name ( n text length -- text length ) \ of names separated by one space
  rot 0 ?do 2dup bl scan 2swap 2drop 1 /string loop
  2dup bl scan nip - ;

0 value rex  0 value wide?  false value bad
: sign-extend ( n size -- n )
  dup 8 = if drop exit then
  8 * 1 swap 1- lshift 2dup and if 2* - else drop then ;
: fetch ( -- byte ) at c@ 1 +to at ;
: fetch-signed { size -- n }
  at @  size 8 <> if 1 size 8 * lshift 1- and then
  size +to at  size sign-extend ;
: operand-size ( -- n ) rex 8 and if 8 else wide? if 2 else 4 then then ;
: size-of ( opcode -- n ) 1 and if operand-size else 1 then ;

: out-register ( n size -- )
  case
    1 of
      rex 0= over 4 8 within and if 4 - s" ah ch dh bh" else
      s" al cl dl bl spl bpl sil dil r8b r9b r10b r11b r12b r13b r14b r15b" then
    endof
    2 of s" ax cx dx bx sp bp si di r8w r9w r10w r11w r12w r13w r14w r15w" endof
    4 of s" eax ecx edx ebx esp ebp esi edi r8d r9d r10d r11d r12d r13d r14d r15d" endof
    drop s" rax rcx rdx rbx rsp rbp rsi rdi r8 r9 r10 r11 r12 r13 r14 r15" 0
  endcase nth-name out ;

\ The byte after most opcodes: a register (M-REG), and a register or place in memory. For some
\ opcodes, the first is a choice among eight instructions instead.
0 value m-mode  0 value m-reg  0 value m-base  0 value m-index
0 value m-scale  0 value m-disp  false value m-relative
: extend ( n rex-bit -- n ) rex and if 8 + then ;
: in-opcode ( opcode -- n ) 7 and 1 extend ;     \ a register in its last three bits
: m-register? ( -- flag ) m-mode 3 = ;           \ rather than a place in memory
: m-choice ( -- n ) m-reg 7 and ;
: read-place ( -- )
  fetch { byte | base disp-size }
  byte 6 rshift to m-mode  byte 3 rshift 7 and 4 extend to m-reg  byte 7 and to base
  -1 to m-index  0 to m-disp  false to m-relative
  m-register? if base 1 extend to m-base exit then
  m-mode 1 = if 1 to disp-size then  m-mode 2 = if 4 to disp-size then
  base 4 = dup if                        \ another byte has the index and the base
    fetch to byte  byte 7 and to base
    1 byte 6 rshift lshift to m-scale
    byte 3 rshift 7 and 2 extend dup 4 = if drop -1 then to m-index
  then 0=                                \ base itself?
  base 5 = m-mode 0= and if to m-relative  4 to disp-size  -1 to m-base
  else drop  base 1 extend to m-base then
  disp-size if disp-size fetch-signed to m-disp then ;

: out-memory ( -- ) \ call when the whole instruction has been read
  [char] [ out-char
  m-relative if at m-disp + out-place else
  m-base m-index and 0< if
    m-disp dup 0< if out-number else out-place then
  else
    m-base 0< 0= if m-base 8 out-register then
    m-index 0< 0= if
      m-base 0< 0= if [char] + out-char then
      m-index 8 out-register
      m-scale 1 <> if [char] * out-char m-scale out-number then
    then
    m-disp if
      m-disp 0> if [char] + out-char then m-disp out-number
    then
  then then
  [char] ] out-char ;
: out-size ( size -- )
  case 1 of s" byte " endof 2 of s" word " endof 4 of s" dword " endof
    drop s" qword " 0 endcase out ;
: out-place-operand ( size -- )
  m-register? if m-base swap out-register else drop out-memory then ;
: out-sized ( size -- ) \ says the size, for when no register tells it
  m-register? 0= if dup out-size then out-place-operand ;
: out-reg ( size -- ) m-reg swap out-register ;
: comma-out ( -- ) s" , " out ;

: out-condition ( n -- )
  15 and s" o no b ae e ne be a s ns p np l ge le g" nth-name out ;
: jump-to ( size -- ) out-space fetch-signed at + out-place ;

\ ---- The operands of an instruction, by the way they are written. All of these read what
\ follows the opcode, and show it after the name. Those with a size take it from the lowest bit
\ of the opcode, and WIDE- ones have the size that the bytes before it say.

0 value op                               \ the opcode
: op-size ( -- n ) op size-of ;
: op-reg  ( size -- ) op in-opcode swap out-register ;
: accumulator ( size -- ) out-space 0 swap out-register ;

: show-place-reg ( size -- ) read-place out-space dup out-place-operand comma-out out-reg ;
: show-reg-place ( size -- ) read-place out-space dup out-reg comma-out out-place-operand ;
: show-place-number ( size bytes -- ) \ of the number, when the place has been read
  fetch-signed out-space swap out-sized comma-out out-immediate ;
: place-reg      ( -- ) op-size show-place-reg ;
: reg-place      ( -- ) op-size show-reg-place ;
: wide-reg-place ( -- ) operand-size show-reg-place ;
: reg-small-place ( -- ) \ of 8 or 16 bits
  read-place out-space operand-size out-reg comma-out  op 1 and 1+ out-sized ;
: reg-place-number ( -- )
  read-place  op 2 and if 1 else operand-size 4 min then fetch-signed
  out-space operand-size out-reg comma-out  operand-size out-place-operand
  comma-out out-immediate ;
: place-number   ( -- ) read-place op-size dup 4 min show-place-number ;
: ax-number      ( -- ) op-size dup accumulator comma-out  4 min fetch-signed out-immediate ;
: arithmetic     ( -- ) op 7 and dup 4 < if 2 < if place-reg else reg-place then else drop ax-number then ;

: reg64          ( -- ) out-space 8 op-reg ;
: wide-reg       ( -- ) out-space operand-size op-reg ;
: ax-reg         ( -- ) operand-size accumulator comma-out operand-size op-reg ;
: reg-byte       ( -- ) out-space 1 op-reg comma-out 1 fetch-signed out-number ;
: reg-number     ( -- )
  wide-reg comma-out  operand-size fetch-signed
  operand-size 4 = if $ffffffff and then out-immediate ;
: one-byte       ( -- ) out-space 1 fetch-signed out-number ;
: four-bytes     ( -- ) out-space 4 fetch-signed out-immediate ;
: place64        ( -- ) read-place out-space 8 out-sized ;
: reg64-place32  ( -- ) read-place out-space 8 out-reg comma-out 4 out-sized ;

: near           ( -- ) 1 jump-to ;
: far            ( -- ) 4 jump-to ;
: if-near        ( -- ) op out-condition near ;            \ these complete the name
: if-far         ( -- ) op out-condition far ;
: if-place       ( -- ) op out-condition read-place out-space 1 out-sized ;
: if-reg-place   ( -- ) op out-condition wide-reg-place ;

: ax-port        ( -- ) op-size accumulator comma-out fetch out-number ;
: port-ax        ( -- ) out-space fetch out-number comma-out 0 op-size out-register ;
: ax-dx          ( -- ) op-size accumulator s" , dx" out ;
: dx-ax          ( -- ) s"  dx, " out 0 op-size out-register ;

\ For some opcodes, a part of the next byte chooses the instruction.
: chosen ( text length -- ) m-choice -rot nth-name out ;
: arithmetic-group ( -- )
  read-place  s" add or adc sbb and sub xor cmp" chosen
  op-size  op $81 = if dup 4 min else 1 then show-place-number ;
: single-group ( -- )
  read-place  s" test test not neg mul imul div idiv" chosen
  op-size  m-choice 2 < if dup 4 min show-place-number else out-space out-sized then ;
: jump-group ( -- )
  read-place  s" inc dec call bad jmp bad push bad" chosen  out-space
  m-choice 2 < if op-size out-sized exit then
  op 1 and 0=  m-choice 1 and or to bad  8 out-sized ;
: shift-group ( -- )
  read-place  s" rol ror rcl rcr shl shr bad sar" chosen  out-space
  m-choice 6 = to bad
  op $10 and 0= if fetch op-size out-sized comma-out out-number exit then
  op-size out-sized  op 2 and if s" , cl" else s" , 1" then out ;
: bit-group ( -- )
  read-place  s" bad bad bad bad bt bts btr btc" chosen  m-choice 4 < to bad
  operand-size 1 show-place-number ;
: page-group ( -- )
  read-place  s" invlpg " out  m-register? m-choice 7 <> or to bad  out-memory ;
: reg-control ( -- )
  read-place  m-register? 0= if true to bad exit then
  out-space m-base 8 out-register  s" , cr" out m-reg out-number ;
: control-reg ( -- )
  read-place  m-register? 0= if true to bad exit then
  s"  cr" out m-reg out-number comma-out  m-base 8 out-register ;

\ ---- The table of opcodes. SHOWS gives those from the first to the last a name and a way to
\ show the operands. DECODED-BY leaves both to a word.

create opcodes 256 cells allot  opcodes 256 cells erase
create long-opcodes 256 cells allot  long-opcodes 256 cells erase     \ after $0f
structure
  cell: way-operands                     \ the word for them
  c: way-name
drop
0 value opcode-table                     \ the one that is filled
: for-opcodes ( first last way -- ) -rot 1+ swap do dup i cells opcode-table + ! loop drop ;
: way, ( name length -- way ) here 0 , -rot here over 1+ allot place-text align ;
: shows ( first last "name" "operands" -- ) parse-name way,  ' over way-operands ! for-opcodes ;
: decoded-by ( first last "word" -- ) s" " way,  ' over way-operands ! for-opcodes ;
: decode-with ( table -- )
  fetch to op  op cells + @ dup 0= if drop true to bad exit then
  dup way-name count out  way-operands @ execute ;

long-opcodes to opcode-table
$01 $01 decoded-by page-group
$20 $20 shows mov     reg-control
$22 $22 shows mov     control-reg
$40 $4f shows cmov    if-reg-place
$80 $8f shows j       if-far
$90 $9f shows set     if-place
$a3 $a3 shows bt      place-reg
$ab $ab shows bts     place-reg
$af $af shows imul    reg-place
$b0 $b1 shows cmpxchg place-reg
$b3 $b3 shows btr     place-reg
$b6 $b7 shows movzx   reg-small-place
$ba $ba decoded-by bit-group
$bb $bb shows btc     place-reg
$bc $bc shows bsf     wide-reg-place
$bd $bd shows bsr     wide-reg-place
$be $bf shows movsx   reg-small-place
$c0 $c1 shows xadd    place-reg
$c8 $cf shows bswap   wide-reg
: long-opcode ( -- ) long-opcodes decode-with ;

opcodes to opcode-table
$00 $05 shows add     arithmetic
$08 $0d shows or      arithmetic
$0f $0f decoded-by long-opcode
$10 $15 shows adc     arithmetic
$18 $1d shows sbb     arithmetic
$20 $25 shows and     arithmetic
$28 $2d shows sub     arithmetic
$30 $35 shows xor     arithmetic
$38 $3d shows cmp     arithmetic
$50 $57 shows push    reg64
$58 $5f shows pop     reg64
$63 $63 shows movsxd  reg64-place32
$68 $68 shows push    four-bytes
$69 $69 shows imul    reg-place-number
$6a $6a shows push    one-byte
$6b $6b shows imul    reg-place-number
$70 $7f shows j       if-near
$80 $81 decoded-by arithmetic-group
$83 $83 decoded-by arithmetic-group
$84 $85 shows test    place-reg
$86 $87 shows xchg    place-reg
$88 $89 shows mov     place-reg
$8a $8b shows mov     reg-place
$8d $8d shows lea     reg-place
$8f $8f shows pop     place64
$90 $97 shows xchg    ax-reg
$a8 $a9 shows test    ax-number
$b0 $b7 shows mov     reg-byte
$b8 $bf shows mov     reg-number
$c0 $c1 decoded-by shift-group
$c6 $c7 shows mov     place-number
$d0 $d3 decoded-by shift-group
$cd $cd shows int     one-byte
$e0 $e0 shows loopne  near
$e1 $e1 shows loope   near
$e2 $e2 shows loop    near
$e4 $e5 shows in      ax-port
$e6 $e7 shows out     port-ax
$e8 $e8 shows call    far
$e9 $e9 shows jmp     far
$eb $eb shows jmp     near
$ec $ed shows in      ax-dx
$ee $ef shows out     dx-ax
$f6 $f7 decoded-by single-group
$fe $ff decoded-by jump-group

\ Instructions without operands come from the list of the assembler. Of several
\ names for the same bytes, the one that was defined first is the usual one.
: plain-size ( parameter -- bytes )
  dup $ffff > if drop 3 else $ff > if 2 else 1 then then ;
: plain-bytes ( node -- n ) node-value @ ins-parameter @ plain-size ;
: matches? { parameter | size -- flag }
  parameter plain-size to size
  size 0 do
    parameter size 1- i - 8 * rshift 255 and  at i + c@ <> if false exit then
  loop true ;
: find-plain ( -- node | 0 )
  { | best node }
  mnemonics @ to node
  begin node while
    node node-value @ ins-writer @ ['] write-plain = if
      node node-value @ ins-parameter @ matches? if
        best if best plain-bytes node plain-bytes <= else true then if node to best then
      then
    then node node-link @ to node
  repeat best ;

\ DPOP and DPUSH are two instructions each.
: stack-register ( address -- n ) \ from the bytes of MOV
  dup 2 + c@ 3 rshift 7 and swap c@ 4 and 2* + ;
: stack-move? ( address opcode -- flag )
  over 1+ c@ =  over c@ $fb and $48 = and
  over 2 + c@ $c7 and $45 = and  swap 3 + c@ 0= and ;
: decode-stack ( -- done? )
  at $8b stack-move? at 4 + l@ $086d8d48 = and if
    s" dpop " out at stack-register 8 out-register 8 +to at true exit then
  at l@ $f86d8d48 = at 4 + $89 stack-move? and if
    s" dpush " out at 4 + stack-register 8 out-register 8 +to at true exit then
  false ;

\ POPCNT, TZCNT and LZCNT look like others with REP in front.
: decode-count ( -- done? )
  at  dup c@ $66 = if 1+ then
  dup c@ $f3 <> if drop false exit then
  1+ 0 to rex  dup c@ $f0 and $40 = if dup c@ to rex 1+ then
  dup c@ $0f <> if drop false exit then
  1+ c@ case
    $b8 of s" popcnt" endof $bc of s" tzcnt" endof $bd of s" lzcnt" endof
    drop false exit
  endcase
  at c@ $66 = to wide?  wide? if 1 +to at then
  1 +to at rex if 1 +to at then 2 +to at
  out wide-reg-place true ;

: decode ( -- )
  false to bad
  decode-stack if exit then
  decode-count if exit then
  begin
    find-plain ?dup while
    dup plain-bytes +to at
    dup node-name count out
    node-value @ ins-parameter @ dup $f0 < swap $f3 > or if exit then   \ REP and LOCK go on
    out-space
  repeat
  false to wide? 0 to rex
  at c@ $66 = if true to wide? 1 +to at then
  at c@ $f0 and $40 = if fetch to rex then
  opcodes decode-with ;

: decode-line ( -- )
  at see-length { start before }
  2 out-spaces decode
  bad at code-end u> or if
    before to see-length  start 1+ to at
    s"   db " out start c@ out-number
  then
  34 column - 1 max out-spaces s" ; " out
  base @ hex
  at start ?do i c@ dup 16 < if [char] 0 out-char then n>text out loop
  base ! out-line ;

: decode-all ( -- )
  code-start to at
  begin at code-end u< while
    2 at mark
    at map-at c@ 3 = if
      [char] . out-char at label-number out-number [char] : out-char out-line then
    decode-line
  repeat ;

: see-code ( xt -- )
  dup code-of over + to code-full-end to code-start  find-end
  clear-map
  clear-text decode-all                  \ finds the labels
  clear-text s" code " out dup word-name out out-line
  decode-all s" end-code" out out-flags ;
