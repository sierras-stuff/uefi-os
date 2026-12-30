\ The assembler, part 2: reading the source, and what stands behind an instruction.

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

64 constant operand-bytes
operand-bytes buffer: op1  operand-bytes buffer: op2  operand-bytes buffer: op3
 0 offset: o-kind
 8 offset: o-size                       \ 0 if it is not known
16 offset: o-reg
24 offset: o-base                       \ of an address. -1 for none
32 offset: o-index                      \ the same
40 offset: o-scale
48 offset: o-disp                       \ or the number itself
56 offset: o-label                      \ -1 for none
: clear-operand ( op -- )
  dup operand-bytes erase  -1 over o-reg !  -1 over o-base !  -1 over o-index !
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
