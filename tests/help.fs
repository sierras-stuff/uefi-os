\ HELP: the text from the word reference.
new
\ expect: nip  a b -- b
\ expect:   Remove the second item.
\ expect:     1 2 nip .s drop <1> 2  ok
help nip
\ Capitals make no difference, and an entry ends where the next one begins.
\ expect: nip  a b -- b
help NIP

\ This looks in the text of help.txt. The flag says whether there was an entry.
system-words internals file-words internals
: described? ( name length -- flag )
  s" help.txt" read-part { name size text length }
  true capture  name size text length .entries  false capture  text length free-file ;
T{ s" dup" described? s" du" described? s" dupp" described? -> true false false }T
\ Names with characters that mean something else in Forth or in a web page, and those of the last entries
T{ s" \" described? s" (" described? s" >=" described? s" 2dup" described? -> true true true true }T
T{ s" transcript-width" described? s" extending" described? -> true true }T
\ Lines of a description are indented, so they do not count as names.
T{ s" Remove" described? s" 5" described? s"  " described? -> false false false }T

\ Without a name, it lists the subjects.
\ expect: subjects
\ expect:     stack       Stack
help
\ A name can be a word and a subject.
\ expect: files  --
\ expect: files  (a subject)
help files

\ expect: error: no-such-word is not in the word reference
help no-such-word
\ The memory for the text is free again, also after an error.
variable before
: look-up ( text length -- ) ['] evaluate catch drop ;
pages-free before !
s" help dup" look-up
\ expect some error
s" help no-such-word" look-up
T{ pages-free -> before @ }T
