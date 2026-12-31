\ HELP shows what the word reference says about a word, or which words there are about a subject.
\
\ tools/make-help.py makes forth/help.txt on the disk of the system from the pages in doc/words/. An entry begins
\ with a line that is not indented and starts with the name. The other lines of an entry are indented or empty.

: entry-start? ( line length -- flag ) if c@ bl > else drop false then ;
: about? { line length name size -- flag } line  line length bl first-of  name size text= ;

\ A name can have two entries, as FILES is both a word and a subject. The one for the word is first.
: .entries { name size text length | line-size shown? found? -- found? }
  begin length 0> while
    text length 10 first-of to line-size
    text line-size entry-start? if
      text line-size name size about? to shown?
      shown? found? 0= and if cr true to found? then
    then
    shown? if text line-size type cr then
    line-size 1+ dup +to text  negate +to length
  repeat found? ;

: help ( "name" -- ) \ without a name, all subjects
  parse-name dup 0= if 2drop s" subjects" then
  s" help.txt" read-part { name size text length }
  name size text length ['] .entries catch
  dup if nip nip nip nip then  text length free-file  throw    \ after an error, four numbers are left
  0= if name size s" is not in the word reference" error-about then ;

export help
