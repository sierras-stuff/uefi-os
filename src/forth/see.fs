\ SEE shows how a word is defined, as text that would define it again.
\
\ A definition in Forth is a list of words with jumps between them. IF, BEGIN and
\ the like are gone, so SEE works out where they must have been. Machine code is
\ disassembled to the syntax that CODE accepts. Comments cannot be recovered.

\ It needs the lists of the assembler, so its words are inside of those.
wordlist see-words

\ ---- The text is collected in a buffer first.

65536 constant max-see
create see-buffer max-see allot
0 value see-length
0 value last-line                        \ where in the buffer the line begins
: see-text ( -- text length ) see-buffer see-length ;
: clear-text ( -- ) 0 to see-length 0 to last-line ;
: out ( text length -- )
  dup see-length + max-see > abort" this word is too long to show"
  tuck see-text + swap move  +to see-length ;
: out-char ( char -- )
  see-length max-see >= abort" this word is too long to show"
  see-text + c!  1 +to see-length ;
: out-line ( -- ) 10 out-char  see-length to last-line ;
: column ( -- n ) see-length last-line - ;
: out-spaces ( n -- ) 0 max 0 ?do bl out-char loop ;

\ ---- Words. See struct word in internal.h.

: word-name  ( xt -- text length ) dup 24 + @ swap 32 + l@ ;
: word-flags ( xt -- flags ) 36 + l@ ;
: immediate? ( xt -- flag ) word-flags 1 and 0<> ;

\ What WORD-KIND returns
0 constant kind-built-in   1 constant kind-code      2 constant kind-forth
3 constant kind-constant   4 constant kind-created   5 constant kind-does
6 constant kind-c          7 constant kind-wordlist

\ Goes through the words of all wordlists, whether they are in use or not. Each
\ word starts with a link to the one before it.
0 value walked-list
: skip-empty ( xt | 0 -- xt | 0 ) \ to the next list, at the end of one
  begin dup 0= while
    drop walked-list next-wordlist dup to walked-list
    dup 0= if exit then @
  repeat ;
: first-word ( -- xt ) 0 to walked-list 0 skip-empty ;
: next-word ( xt -- xt | 0 ) @ skip-empty ;

: out-flags ( xt -- )
  dup immediate? if s"  immediate" out then
  word-flags 2 and if s"  compile-only" out then ;

\ ---- Definitions in Forth. An item is a word in the list and what belongs to it:
\ a number, the target of a jump, or a text.

' (literal) constant x-literal   ' (s") constant x-text
' branch constant x-branch       ' 0branch constant x-0branch
' (do) constant x-do             ' (?do) constant x-?do
' (loop) constant x-loop         ' (+loop) constant x-+loop
' unloop constant x-unloop       ' (does>) constant x-does
' type constant x-type           ' error constant x-error
' over constant x-over           ' = constant x-=
' drop constant x-drop
' compile, constant x-compile,   ' ! constant x-!    ' +! constant x-+!

0 value items-start  0 value items-end
: item-size ( item -- n )
  dup @ x-text = if cell+ @ 23 + -8 and exit then
  @ dup x-literal = over x-branch = or over x-0branch = or over x-?do = or
  over x-loop = or swap x-+loop = or if 16 else 8 then ;
: next-item ( item -- item ) dup item-size + ;

\ For each cell: 1 if an item starts there, plus 2 if something jumps to it
16384 constant max-cells
create item-map max-cells allot
: item-flags ( address -- address ) items-start - 8 / item-map + ;
: in-items? ( address -- flag ) items-start items-end within ;
: item? ( address -- flag ) dup in-items? if item-flags c@ 1 and 0<> else drop false then ;
: item-is? ( address xt -- flag )
  over item? if swap @ = else 2drop false then ;

: target ( item -- address ) cell+ @ ;
: jump? ( item -- flag ) @ dup x-branch = swap x-0branch = or ;
: forward? ( item -- flag ) dup target u< ;
: forward-if? ( item -- flag )
  dup @ x-0branch = if forward? else drop false then ;
: loop-end? ( address -- flag ) dup x-loop item-is? swap x-+loop item-is? or ;

\ LEAVE is UNLOOP and a jump to just after the loop.
: leave? ( unloop-item -- flag )
  dup cell+ x-branch item-is? 0= if drop false exit then
  dup cell+ target 16 -                              \ item loop
  dup loop-end? if target swap u> 0= else 2drop false then ;
: leave-jump? ( branch-item -- flag )
  8 - dup x-unloop item-is? if leave? else drop false then ;

\ An IF or WHILE does not need a THEN of its own if it jumps to just after an
\ ELSE or REPEAT. If more than one does, that goes with the last of them.
: later-if? ( item end -- flag ) \ is there one with the same target?
  over target >r swap next-item
  begin 2dup u> while
    dup forward-if? if dup target r@ = if r> drop 2drop true exit then then
    next-item
  repeat 2drop r> drop false ;
: taken? ( if-item -- flag )
  dup target 16 -                                    \ item end
  2dup u< 0= if 2drop false exit then
  dup x-branch item-is? 0= if 2drop false exit then
  dup leave-jump? if 2drop false exit then
  dup forward? 0= if 2dup target u< if 2drop false exit then then
  later-if? 0= ;

\ An IF that jumps out of a BEGIN loop has to be a WHILE.
: while? ( if-item -- flag )
  dup next-item begin dup items-end u< while         \ item other
    dup jump? if dup forward? 0= if
      2dup target u< 0= if 2dup swap target u< if 2drop true exit then then
    then then next-item
  repeat 2drop false ;

: repeat? ( branch-item -- flag ) \ or else AGAIN
  items-start begin 2dup u> while
    dup forward-if? if
      2dup target 16 - = if dup taken? if 2drop true exit then then
    then next-item
  repeat 2drop false ;

: targeted? ( address -- flag )
  dup in-items? if item-flags c@ 2 and 0<> else drop false then ;
: map-items ( -- )
  items-end items-start - 8 / max-cells > abort" this word is too long to show"
  item-map max-cells erase
  items-start begin dup items-end u< while
    dup item-flags dup c@ 1 or swap c!
    dup jump? if dup target in-items? if
      dup target item-flags dup c@ 2 or swap c! then then
    next-item
  repeat drop ;
\ Whether an item is a certain word, and always follows the one before it.
: follows? ( address xt -- flag )
  over targeted? if 2drop false else item-is? then ;

\ ABORT" is IF, a text, ERROR and THEN.
: abort? ( if-item -- flag )
  dup 16 + x-text follows? 0= if drop false exit then
  dup 16 + next-item                                 \ item error-item
  dup x-error follows? if cell+ swap target = else 2drop false then ;

\ OF is OVER = IF DROP. ENDOF is ELSE, and ENDCASE is DROP and a THEN for each
\ ENDOF. So all of a CASE jump to one address, its end.
: of-else ( over-item -- item ) 16 + target 16 - ;
: maybe-of-end ( item -- address | 0 ) \ if it looks like an OF
  dup x-over item-is? 0= if drop 0 exit then
  dup 8 + x-= follows?  over 16 + x-0branch follows? and
  over 32 + x-drop follows? and 0= if drop 0 exit then
  dup 16 + forward? 0= if drop 0 exit then
  of-else dup x-branch item-is? 0= if drop 0 exit then
  dup forward? 0= if drop 0 exit then
  target dup 8 - x-drop item-is? 0= if drop 0 then ;
\ TAKEN? is slow, so it comes last.
: of-end ( item -- address | 0 ) \ if it can be an OF
  dup maybe-of-end dup if swap 16 + taken? 0= if drop 0 then else nip then ;
: first-of ( end -- item | 0 )
  items-start begin 2dup u> while
    dup maybe-of-end 2 pick = if dup of-end if nip exit then then
    next-item
  repeat 2drop 0 ;
: of-with-else ( branch-item -- item | 0 )
  items-start begin 2dup u> while
    dup maybe-of-end if dup of-else 2 pick = if
      dup of-end if nip exit then then then
    next-item
  repeat 2drop 0 ;
\ It is no CASE if there is another jump to its end from inside.
: ends-case? ( address -- flag )
  dup first-of dup 0= if nip exit then               \ end item
  begin 2dup u> while
    dup jump? if 2dup target = if
      dup @ x-branch = if dup of-with-else else dup taken? then
      0= if 2drop false exit then
    then then next-item
  repeat 2drop true ;
\ Each part of a long CASE asks this about the same address, so keep the answer.
0 value asked-end  false value asked-answer
: case-end? ( address -- flag )
  dup asked-end <> if dup to asked-end  dup ends-case? to asked-answer then
  drop asked-answer ;
: of? ( item -- flag ) of-end dup if case-end? then ;
: endof? ( branch-item -- flag )
  dup target 8 - x-drop item-is? 0= if drop false exit then
  of-with-else dup if of? then ;
: first-of? ( item -- flag ) dup of? if dup of-end first-of = else drop false then ;

: thens-at ( address -- n )
  dup targeted? 0= if drop 0 exit then
  0 items-start begin dup items-end u< while         \ address n item
    dup jump? if dup forward? if dup target 3 pick = if
      dup @ x-0branch = if dup taken? over abort? or else
      dup leave-jump? over endof? or then
      0= if swap 1+ swap then
    then then then next-item
  repeat drop nip ;
: begins-at ( address -- n )
  dup targeted? 0= if drop 0 exit then
  0 items-start begin dup items-end u< while
    dup jump? if dup forward? 0= if dup target 3 pick = if
      swap 1+ swap
    then then then next-item
  repeat drop nip ;

\ Layout: a short definition fits in one line. Others get a line for each part.
64 constant see-width
false value several-lines
0 value depth-of-lines
false value new-line-due

: start-token ( length -- )
  several-lines if
    column + 1+ see-width > new-line-due or if
      out-line depth-of-lines 2* out-spaces
    else bl out-char then
    false to new-line-due
  else drop bl out-char then ;
: out-token ( text length -- ) dup start-token out ;
: out-opening ( text length -- )
  out-token 1 +to depth-of-lines true to new-line-due ;
: out-closing ( text length -- )
  -1 +to depth-of-lines true to new-line-due out-token true to new-line-due ;
: out-name ( xt text length -- ) \ a word that takes the name of another
  dup 3 pick word-name nip + 1+ start-token  out bl out-char word-name out ;
: out-quote ( -- ) [char] " out-char ;
: out-quoted ( text length text length -- ) \ and one that takes a text, like S"
  dup 3 pick + 3 + start-token out out-quote bl out-char out out-quote ;

: item-text ( text-item -- text length ) cell+ dup cell+ swap @ ;
: show-text ( item -- item )
  dup item-text  2 pick next-item x-type follows? if
    s" ." out-quoted next-item
  else s" s" out-quoted then next-item ;

: constant-of ( address -- xt | 0 ) \ if it is where a constant is kept
  40 - dup word-exists? if
    dup word-kind kind-constant = 0= if drop 0 then
  else drop 0 then ;
: show-literal ( item -- item )
  dup target over next-item                          \ item n next
  over word-exists? if
    dup x-compile, follows? 2 pick immediate? 0= and if
      swap s" postpone" out-name nip next-item exit
    then
    swap s" [']" out-name nip exit
  then
  over constant-of if
    dup x-! follows? if
      swap constant-of s" to" out-name nip next-item exit then
    dup x-+! follows? if
      swap constant-of s" +to" out-name nip next-item exit then
  then
  swap n>text out-token nip ;

: constant-item? ( address -- flag )
  dup item? if @ word-kind kind-constant = else drop false then ;
\ CASE leaves no trace. It is shown before the number in front of the first OF.
: case-value? ( item -- flag )
  dup x-literal item-is? over constant-item? or if
    next-item dup targeted? 0= swap first-of? and
  else drop false then ;
: after-value? ( of-item -- flag )
  dup targeted? if drop false exit then
  dup 16 - x-literal item-is? swap 8 - constant-item? or ;

0 value seen                             \ the word that SEE is about
: show-item ( item -- item )
  dup thens-at  0 ?do s" then" out-closing loop
  dup begins-at 0 ?do s" begin" out-opening loop
  dup case-value? if s" case" out-opening then
  dup of? if
    dup first-of? if dup after-value? 0= if s" case" out-opening then then
    s" of" out-opening 40 + exit
  then
  dup @ case
    x-literal of show-literal exit endof
    x-text    of show-text exit endof
    x-0branch of
      dup abort? if
        16 + dup item-text s" abort" out-quoted next-item next-item exit then
      dup forward? 0= if s" until" out-closing else
      dup while? if s" while" out-token true to new-line-due
      else s" if" out-opening then then
    endof
    x-branch of
      dup forward? if
        dup endof? if s" endof" out-closing else
        s" else" out-closing 1 +to depth-of-lines then else
      dup repeat? if s" repeat" else s" again" then out-closing then
    endof
    x-drop of
      dup next-item case-end? if s" endcase" out-closing else s" drop" out-token then
    endof
    x-do of s" do" out-opening endof
    x-?do of s" ?do" out-opening endof
    x-loop of s" loop" out-closing endof
    x-+loop of s" +loop" out-closing endof
    x-does of true to new-line-due s" does>" out-token endof
    x-unloop of
      dup leave? if s" leave" out-token next-item else s" unloop" out-token then
    endof
    seen of s" recurse" out-token endof
    dup immediate? if dup s" postpone" out-name else dup word-name out-token then
  endcase next-item ;

\ Shows the items up to the EXIT that ; put at the end.
: show-items ( -- )
  map-items
  1 to depth-of-lines  several-lines to new-line-due
  items-start begin dup items-end 8 - u< while show-item repeat
  dup thens-at  0 ?do s" then" out-closing loop
  begins-at 0 ?do s" begin" out-opening loop
  false to new-line-due s" ;" out-token ;

: body-end ( xt -- address ) dup 40 + swap 16 + @ + ;
: definition-text ( xt -- )
  dup to seen  dup >body to items-start  dup body-end to items-end
  0 to asked-end
  clear-text  [char] : out-char bl out-char dup word-name out
  show-items out-flags ;
: see-forth ( xt -- )
  false to several-lines dup definition-text
  see-length see-width > if true to several-lines definition-text else drop then ;

\ Words made with a word that uses DOES>. That contains the code they run.
: maker ( address -- xt | 0 )
  first-word begin dup while
    dup word-kind kind-forth = if
      2dup dup >body swap body-end within if nip exit then
    then next-word
  repeat nip ;
: out-hex ( n -- ) base @ >r hex n>text s" 0x" out out r> base ! ;
: see-does ( xt -- )
  0 to seen clear-text
  dup 16 + @ dup maker                               \ xt code maker
  s" \ " out 2 pick word-name out s"  was made with " out dup word-name out
  s" . Its data is at " out 2 pick >body out-hex s" . It runs:" out
  body-end to items-end to items-start  0 to asked-end
  true to several-lines show-items out-flags ;

\ ---- Machine code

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
  rot 0 ?do 2dup bl scan 2swap 2drop 1- swap 1+ swap loop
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

\ The byte after most opcodes: a register, and a register or place in memory
0 value m-mode  0 value m-reg  0 value m-base  0 value m-index
0 value m-scale  0 value m-disp  false value m-relative
: extend ( n rex-bit -- n ) rex and if 8 + then ;
: read-place ( -- )
  fetch dup 6 rshift to m-mode  dup 3 rshift 7 and 4 extend to m-reg  7 and
  -1 to m-index  0 to m-disp  false to m-relative
  m-mode 3 = if 1 extend to m-base exit then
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
  m-mode 3 = if m-base swap out-register else drop out-memory then ;
: out-sized ( size -- ) \ says the size, for when no register tells it
  m-mode 3 <> if dup out-size then out-place-operand ;
: out-reg ( size -- ) m-reg swap out-register ;
: comma-out ( -- ) s" , " out ;

: arithmetic-name ( n -- ) s" add or adc sbb and sub xor cmp" nth-name out ;
: out-condition ( n -- )
  15 and s" o no b ae e ne be a s ns p np l ge le g" nth-name out ;
: jump-to ( size -- ) bl out-char fetch-signed at + out-place ;

\ OP-PLACE-REG shows "place, register" and OP-REG-PLACE the reverse. The name is
\ already there.
: op-place-reg ( opcode -- )
  size-of read-place bl out-char dup out-place-operand comma-out out-reg ;
: op-reg-place ( opcode -- )
  size-of read-place bl out-char dup out-reg comma-out out-place-operand ;
: op-place-number ( size bytes -- ) \ of the number
  fetch-signed bl out-char swap out-sized comma-out out-immediate ;
: accumulator ( size -- ) bl out-char 0 swap out-register ;

: decode-group3 ( opcode -- )
  size-of read-place m-reg 7 and dup 2 < if
    drop s" test" out dup 4 min op-place-number exit then
  2 - s" not neg mul imul div idiv" nth-name out bl out-char out-sized ;
: decode-group5 ( opcode -- )
  dup size-of read-place m-reg 7 and                 \ opcode size n
  dup 2 < if s" inc dec" nth-name out bl out-char out-sized drop exit then
  nip swap 1 and 0= if drop true to bad exit then
  dup 2 = if s" call" out else dup 4 = if s" jmp" out else dup 6 = if
    s" push" out else true to bad then then then drop
  bl out-char 8 out-sized ;
: decode-shift ( opcode -- )
  dup size-of read-place
  m-reg 7 and s" rol ror rcl rcr shl shr bad sar" nth-name out bl out-char
  m-reg 7 and 6 = if true to bad then
  over $10 and if out-sized comma-out 2 and if s" cl" else s" 1" then out
  else 1 fetch-signed 255 and swap out-sized comma-out out-number drop then ;

: decode-0f ( -- )
  fetch
  dup $f0 and case
    $40 of s" cmov" out out-condition 1 op-reg-place exit endof
    $80 of s" j" out out-condition 4 jump-to exit endof
    $90 of s" set" out out-condition read-place bl out-char 1 out-sized exit endof
  endcase
  dup $f8 and $c8 = if
    s" bswap" out 7 and 1 extend bl out-char operand-size out-register exit then
  dup case
    $01 of drop read-place m-mode 3 = m-reg 7 and 7 <> or if true to bad then
      s" invlpg " out out-memory exit endof
    $20 of drop read-place s" mov " out m-base 8 out-register comma-out
      s" cr" out m-reg out-number exit endof
    $22 of drop read-place s" mov cr" out m-reg out-number comma-out
      m-base 8 out-register exit endof
    $af of s" imul" out op-reg-place exit endof
    $a3 of s" bt" out op-place-reg exit endof
    $ab of s" bts" out op-place-reg exit endof
    $b3 of s" btr" out op-place-reg exit endof
    $bb of s" btc" out op-place-reg exit endof
    $ba of drop read-place m-reg 7 and dup 4 < if true to bad then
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
  if read-place bl out-char operand-size out-reg comma-out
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
    $50 of s" push " out 7 and 1 extend 8 out-register exit endof
    $58 of s" pop " out 7 and 1 extend 8 out-register exit endof
    $90 of s" xchg" out 7 and 1 extend operand-size dup accumulator comma-out
      out-register exit endof
    $b0 of s" mov " out 7 and 1 extend 1 out-register comma-out
      1 fetch-signed out-number exit endof
    $b8 of s" mov " out 7 and 1 extend operand-size out-register comma-out
      operand-size fetch-signed
      operand-size 4 = if $ffffffff and then out-immediate exit endof
  endcase
  dup $f0 and $70 = if s" j" out out-condition 1 jump-to exit then
  dup $fc and $88 = if
    s" mov" out dup 2 and if op-reg-place else op-place-reg then exit then
  dup $fc and $d0 = over $fe and $c0 = or if decode-shift exit then
  dup case
    $e4 of drop s" in al, " out 1 fetch-signed 255 and out-number exit endof
    $e5 of drop s" in" out operand-size accumulator comma-out
      1 fetch-signed 255 and out-number exit endof
    $e6 of drop 1 fetch-signed 255 and s" out " out out-number comma-out
      0 1 out-register exit endof
    $e7 of drop 1 fetch-signed 255 and s" out " out out-number comma-out
      0 operand-size out-register exit endof
    $ec of s" in" out size-of accumulator s" , dx" out exit endof
    $ed of s" in" out size-of accumulator s" , dx" out exit endof
    $ee of drop s" out dx, al" out exit endof
    $ef of drop s" out dx, " out 0 operand-size out-register exit endof
    $63 of drop read-place s" movsxd " out 8 out-reg comma-out 4 out-sized exit endof
    $68 of drop s" push " out 4 fetch-signed out-immediate exit endof
    $6a of drop s" push " out 1 fetch-signed out-number exit endof
    $80 of read-place m-reg 7 and arithmetic-name size-of 1 op-place-number exit endof
    $81 of read-place m-reg 7 and arithmetic-name
      size-of dup 4 min op-place-number exit endof
    $83 of read-place m-reg 7 and arithmetic-name size-of 1 op-place-number exit endof
    $84 of s" test" out op-place-reg exit endof
    $85 of s" test" out op-place-reg exit endof
    $86 of s" xchg" out op-place-reg exit endof
    $87 of s" xchg" out op-place-reg exit endof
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
    $f6 of decode-group3 exit endof  $f7 of decode-group3 exit endof
    $fe of decode-group5 exit endof  $ff of decode-group5 exit endof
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
    bl out-char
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

\ ----

: see-word ( xt -- ) \ leaves the result in SEE-TEXT
  dup word-kind case
    kind-built-in of see-code endof
    kind-code     of see-code endof
    kind-forth    of see-forth endof
    kind-does     of see-does endof
    kind-constant of clear-text
      dup execute n>text out s"  constant " out dup word-name out
      out-flags endof
    kind-created  of clear-text
      s" create " out dup word-name out
      s"   \ Its data is at " out dup >body out-hex
      s" . The first cell is " out >body @ n>text out endof
    kind-wordlist of clear-text
      s" wordlist " out word-name out endof
    drop clear-text s" \ " out word-name out
    s"  is written in C. See src/forth." out 0
  endcase ;

\ For FORGET, an address that stays here would count as a use of the word.
: clear-addresses ( -- )
  0 to seen  0 to items-start  0 to items-end  0 to at  0 to asked-end
  0 to code-start  0 to code-end  0 to code-full-end ;

: see ( "name" -- ) alone ' see-word clear-addresses cr see-text type cr ;

public see-text see-word see
forth
