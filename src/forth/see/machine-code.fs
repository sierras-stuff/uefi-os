\ SEE, part 2: the disassembler, for words in machine code.

0 value code-start  0 value code-end  0 value code-full-end
0 value at                               \ what to decode next

\ For each byte: 1 if something jumps to it, plus 2 if an instruction starts there
create code-map max-code 32 + allot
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
: kernel-name ( address -- text length true | false )
  (kernel-names) begin dup while
    2dup cell+ @ = if nip dup 16 + @ swap 24 + @ true exit then @
  repeat nip ;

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
: fetch-signed ( size -- n )
  at @ over 8 <> if 1 2 pick 8 * lshift 1- and then
  over +to at swap sign-extend ;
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
  fetch dup 6 rshift to m-mode  dup 3 rshift 7 and 4 extend to m-reg  7 and
  -1 to m-index  0 to m-disp  false to m-relative
  m-register? if 1 extend to m-base exit then
  0 swap                                             \ disp-size base
  dup 4 = if
    drop fetch
    1 over 6 rshift lshift to m-scale
    dup 3 rshift 7 and 2 extend dup 4 = if drop -1 then to m-index
    7 and dup 5 = m-mode 0= and if 2drop 4 -1 else 1 extend then
  else
    dup 5 = m-mode 0= and if 2drop 4 -1 true to m-relative
    else 1 extend then
  then to m-base
  m-mode 1 = if drop 1 then  m-mode 2 = if drop 4 then
  ?dup if fetch-signed to m-disp then ;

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

: arithmetic-name ( n -- ) s" add or adc sbb and sub xor cmp" nth-name out ;
: out-condition ( n -- )
  15 and s" o no b ae e ne be a s ns p np l ge le g" nth-name out ;
: jump-to ( size -- ) out-space fetch-signed at + out-place ;

\ OP-PLACE-REG shows "place, register" and OP-REG-PLACE the reverse. The name is
\ already there.
: op-place-reg ( opcode -- )
  size-of read-place out-space dup out-place-operand comma-out out-reg ;
: op-reg-place ( opcode -- )
  size-of read-place out-space dup out-reg comma-out out-place-operand ;
: op-place-number ( size bytes -- ) \ of the number
  fetch-signed out-space swap out-sized comma-out out-immediate ;
: accumulator ( size -- ) out-space 0 swap out-register ;

: decode-group3 ( opcode -- )
  size-of read-place m-choice dup 2 < if
    drop s" test" out dup 4 min op-place-number exit then
  2 - s" not neg mul imul div idiv" nth-name out out-space out-sized ;
: decode-group5 ( opcode -- )
  dup size-of read-place m-choice                 \ opcode size n
  dup 2 < if s" inc dec" nth-name out out-space out-sized drop exit then
  nip swap 1 and 0= if drop true to bad exit then
  dup 2 = if s" call" out else dup 4 = if s" jmp" out else dup 6 = if
    s" push" out else true to bad then then then drop
  out-space 8 out-sized ;
: decode-shift ( opcode -- )
  dup size-of read-place
  m-choice s" rol ror rcl rcr shl shr bad sar" nth-name out out-space
  m-choice 6 = if true to bad then
  over $10 and if out-sized comma-out 2 and if s" cl" else s" 1" then out
  else fetch swap out-sized comma-out out-number drop then ;

: decode-0f ( -- )
  fetch
  dup $f0 and case
    $40 of s" cmov" out out-condition 1 op-reg-place exit endof
    $80 of s" j" out out-condition 4 jump-to exit endof
    $90 of s" set" out out-condition read-place out-space 1 out-sized exit endof
  endcase
  dup $f8 and $c8 = if
    s" bswap" out in-opcode out-space operand-size out-register exit then
  dup case
    $01 of drop read-place m-register? m-choice 7 <> or if true to bad then
      s" invlpg " out out-memory exit endof
    $20 of drop read-place m-register? 0= if true to bad exit then
      s" mov " out m-base 8 out-register comma-out
      s" cr" out m-reg out-number exit endof
    $22 of drop read-place m-register? 0= if true to bad exit then
      s" mov cr" out m-reg out-number comma-out
      m-base 8 out-register exit endof
    $af of s" imul" out op-reg-place exit endof
    $a3 of s" bt" out op-place-reg exit endof
    $ab of s" bts" out op-place-reg exit endof
    $b3 of s" btr" out op-place-reg exit endof
    $bb of s" btc" out op-place-reg exit endof
    $ba of drop read-place m-choice dup 4 < if true to bad then
      3 and s" bt bts btr btc" nth-name out
      operand-size 1 op-place-number exit endof
    $bc of drop s" bsf" out 1 op-reg-place exit endof
    $bd of s" bsr" out op-reg-place exit endof
  endcase
  dup $fe and case
    $b0 of s" cmpxchg" out op-place-reg exit endof
    $c0 of s" xadd" out op-place-reg exit endof
    $b6 of s" movzx" out true endof
    $be of s" movsx" out true endof
    false swap
  endcase
  if read-place out-space operand-size out-reg comma-out
    1 and 1+ out-sized
  else drop true to bad then ;

: decode-main ( -- )
  fetch
  dup $0f = if drop decode-0f exit then
  dup $40 < over 7 and 6 < and if
    dup 3 rshift arithmetic-name
    dup 7 and case
      0 of op-place-reg endof  1 of op-place-reg endof
      2 of op-reg-place endof  3 of op-reg-place endof
      drop size-of dup accumulator comma-out
      4 min fetch-signed out-immediate 0
    endcase exit
  then
  dup $f8 and case
    $50 of s" push " out in-opcode 8 out-register exit endof
    $58 of s" pop " out in-opcode 8 out-register exit endof
    $90 of s" xchg" out in-opcode operand-size dup accumulator comma-out
      out-register exit endof
    $b0 of s" mov " out in-opcode 1 out-register comma-out
      1 fetch-signed out-number exit endof
    $b8 of s" mov " out in-opcode operand-size out-register comma-out
      operand-size fetch-signed
      operand-size 4 = if $ffffffff and then out-immediate exit endof
  endcase
  dup $f0 and $70 = if s" j" out out-condition 1 jump-to exit then
  dup $fc and $88 = if
    s" mov" out dup 2 and if op-reg-place else op-place-reg then exit then
  dup $fe and case                       \ the lowest bit gives the size
    $84 of s" test" out op-place-reg exit endof
    $86 of s" xchg" out op-place-reg exit endof
    $ec of s" in" out size-of accumulator s" , dx" out exit endof
    $f6 of decode-group3 exit endof
    $fe of decode-group5 exit endof
  endcase
  dup $fc and $d0 = over $fe and $c0 = or if decode-shift exit then
  dup case
    $e4 of drop s" in al, " out fetch out-number exit endof
    $e5 of drop s" in" out operand-size accumulator comma-out
      fetch out-number exit endof
    $e6 of drop fetch s" out " out out-number comma-out
      0 1 out-register exit endof
    $e7 of drop fetch s" out " out out-number comma-out
      0 operand-size out-register exit endof
    $ee of drop s" out dx, al" out exit endof
    $ef of drop s" out dx, " out 0 operand-size out-register exit endof
    $63 of drop read-place s" movsxd " out 8 out-reg comma-out 4 out-sized exit endof
    $68 of drop s" push " out 4 fetch-signed out-immediate exit endof
    $6a of drop s" push " out 1 fetch-signed out-number exit endof
    $80 of read-place m-choice arithmetic-name size-of 1 op-place-number exit endof
    $81 of read-place m-choice arithmetic-name
      size-of dup 4 min op-place-number exit endof
    $83 of read-place m-choice arithmetic-name size-of 1 op-place-number exit endof
    $8d of s" lea" out op-reg-place exit endof
    $8f of drop read-place s" pop " out 8 out-sized exit endof
    $a8 of drop s" test al, " out 1 fetch-signed out-number exit endof
    $a9 of drop s" test" out operand-size dup accumulator comma-out
      4 min fetch-signed out-immediate exit endof
    $c6 of s" mov" out read-place size-of 1 op-place-number exit endof
    $c7 of s" mov" out read-place size-of dup 4 min op-place-number exit endof
    $e0 of drop s" loopne" out 1 jump-to exit endof
    $e1 of drop s" loope" out 1 jump-to exit endof
    $e2 of drop s" loop" out 1 jump-to exit endof
    $e8 of drop s" call" out 4 jump-to exit endof
    $e9 of drop s" jmp" out 4 jump-to exit endof
    $eb of drop s" jmp" out 1 jump-to exit endof
  endcase
  dup $fd and $69 = if
    2 and if 1 else operand-size 4 min then
    read-place fetch-signed
    s" imul " out operand-size out-reg comma-out
    operand-size out-place-operand comma-out out-immediate exit
  then
  drop true to bad ;

\ Instructions without operands come from the list of the assembler. Of several
\ names for the same bytes, the one that was defined first is the usual one.
: plain-size ( parameter -- bytes )
  dup $ffff > if drop 3 else $ff > if 2 else 1 then then ;
: matches? ( parameter -- flag )
  dup plain-size dup 0 do                            \ parameter size
    2dup 1- i - 8 * rshift 255 and at i + c@ <> if
      2drop false unloop exit then
  loop 2drop true ;
: find-plain ( -- node | 0 )
  0 mnemonics @ begin dup while                      \ best node
    dup cell+ @ dup cell+ @ ['] write-plain = if
      @ matches? if
        over if over cell+ @ @ plain-size over cell+ @ @ plain-size > 0=
        else true then
        if nip dup then
      then
    else drop then @
  repeat drop ;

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
  out 1 op-reg-place true ;

: decode ( -- )
  false to bad
  decode-stack if exit then
  decode-count if exit then
  begin
    find-plain ?dup while
    dup cell+ @ @ plain-size +to at
    dup 2 cells + count out
    cell+ @ @ dup $f0 < swap $f3 > or if exit then   \ REP and LOCK go on
    out-space
  repeat
  false to wide? 0 to rex
  at c@ $66 = if true to wide? 1 +to at then
  at c@ $f0 and $40 = if fetch to rex then
  decode-main ;

: decode-line ( -- )
  at see-length                                      \ start length
  2 out-spaces decode
  bad at code-end u> or if
    to see-length  dup 1+ to at
    s"   db " out dup c@ out-number
  else drop then
  34 column - 1 max out-spaces s" ; " out
  base @ >r hex
  at over - 0 do
    dup i + c@ dup 16 < if [char] 0 out-char then n>text out loop
  r> base !
  drop out-line ;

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
  code-map max-code 32 + erase
  clear-text decode-all                  \ finds the labels
  clear-text s" code " out dup word-name out out-line
  decode-all s" end-code" out out-flags ;
