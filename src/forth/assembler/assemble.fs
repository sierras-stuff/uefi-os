\ The assembler, part 4: goes through the source line by line, and CODE.

variable ins-name  variable ins-length
: starts-with ( text length -- flag )
  dup ins-length @ < if ins-name @ over text= else 2drop false then ;
: condition-after ( length -- condition true | false )
  ins-name @ over + ins-length @ rot - conditions find-name ;

: find-instruction ( name length -- parameter xt )
  2dup ins-length ! ins-name !
  2dup mnemonics find-name if nip nip dup ins-parameter @ swap ins-writer @ exit then
  s" j" starts-with if 1 condition-after if
    nip nip ['] write-jump-if exit then then
  s" set" starts-with if 3 condition-after if
    nip nip ['] write-set-if exit then then
  s" cmov" starts-with if 4 condition-after if
    nip nip ['] write-move-if exit then then
  2dup last-char [char] : = if s" is not a label; labels start with a dot"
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
  0 code-length !  0 label-count !  0 fixup-count !  -1 rip-at ! ;

public code
