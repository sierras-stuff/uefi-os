\ SEE, part 3: chooses how to show a word by its kind.

\ The address of a variable or value, or of a variable in C
: out-variable ( address -- )
  dup kernel-name if s"  kernel' " out out drop else
    s"  ' " out 0 >body - word-name out  s"  >body" out then ;
\ A word for a function in C
: see-function { xt text length -- }
  clear-text
  xt >body cell+ @ n>text out  bl out-char  text length out  bl out-char  xt word-name out
  xt >body @ kernel-name if bl out-char out then  xt out-flags ;

: see-c-word { xt -- } \ C code works with the stacks itself
  clear-text
  xt >does @ kernel-name if
    s" c-word: " out  xt word-name out  bl out-char out  xt out-flags exit then
  s" \ " out  xt word-name out  s"  is written in C. See src/kernel." out ;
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
    kind-offset   of clear-text
      dup >body @ n>text out s"  offset: " out word-name out endof
    kind-part     of clear-text
      dup >body @ n>text out  dup >body cell+ @ out-variable
      s"  part-of: " out dup word-name out  out-flags endof
    kind-table    of clear-text
      dup >body cell+ @ n>text out s"  " out dup >body @ n>text out
      s"  table: " out word-name out endof
    kind-procedure of s" procedure:" see-function endof
    kind-function  of s" function:" see-function endof
    kind-test      of s" test:" see-function endof
    kind-wordlist of clear-text
      s" wordlist " out word-name out endof
    drop see-c-word 0
  endcase ;

\ For FORGET, an address that stays here would count as a use of the word.
: clear-addresses ( -- )
  0 to seen  0 to items-start  0 to items-end  0 to at  0 to asked-end
  0 to code-start  0 to code-end  0 to code-full-end ;

: see ( "name" -- ) alone ' see-word clear-addresses cr see-text type cr ;

export see-text see-word see
