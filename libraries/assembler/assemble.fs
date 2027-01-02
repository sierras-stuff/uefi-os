\ The assembler, part 4: goes through the source line by line, and CODE.

variable ins-name  variable ins-length
: starts-with ( text length -- flag )
  dup ins-length @ < if ins-name @ over text= else 2drop false then ;
: condition-after ( length -- condition true | false )
  ins-name @ over + ins-length @ rot - conditions find-name ;

: find-instruction { name length -- parameter xt }
  length ins-length !  name ins-name !
  name length mnemonics find-name if dup ins-parameter @ swap ins-writer @ exit then
  s" j" starts-with if 1 condition-after if ['] write-jump-if exit then then
  s" set" starts-with if 3 condition-after if ['] write-set-if exit then then
  s" cmov" starts-with if 4 condition-after if ['] write-move-if exit then then
  name length  2dup last-char [char] : = if s" is not a label; labels start with a dot"
  else s" is not an instruction" then error-about ;

\ These instructions are about one processor, such as its interrupts, or about devices. The interrupts of the timer and of most
\ devices only reach the first processor, where HLT therefore waits for them. A word with one of them gets the flag of
\ FIRST-ONLY, so that it has the same effect in a task, which can visit other processors. ANY-PROCESSOR removes the flag.
names: processor-instructions
: processor-instructions: ( count "names" -- ) 0 do 0 parse-name processor-instructions add-name loop ;
10 processor-instructions: cli sti hlt popfq rdmsr wrmsr wbinvd invlpg in out

: write-instruction ( name length -- )
  2dup processor-instructions find-name if drop true to for-first? then
  find-instruction  4 osize !  0 prefix !  false jumping !  execute  finish-rip ;

: assemble-next ( -- done? )
  chunk dup 0= abort" this character does not belong here"
  dup >in +!
  2dup s" end-code" text= if
    2drop word-calls, resolve-labels code-buffer code-length @ finish-code
    forget-uses  for-first? if first-only then
    true exit then
  over c@ [char] . = if
    2dup last-char [char] : <> if s" needs a colon, if it is a label" error-about then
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
  clear-code  0 label-count !  0 fixup-count !  -1 rip-at !  false to for-first? ;

export code
