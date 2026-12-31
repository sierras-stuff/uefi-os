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

\ ---- HELP-ABOUT
\ A line has the name and the first sentence. This also finds names, and ignores capitals.
\ expect: ?dup              Copy the top item unless it is 0.
help-about ?DUP

\ The parts, with an entry made here. Two blanks begin a line of a description, and four an example.
create sample 200 allot
: sample-line ( text length -- ) sample append-text 10 sample append-char ;
s" " sample place-text
s" paint  n --" sample-line  s" " sample-line  s"   Choose a colour. It is for" sample-line
s"   the next box." sample-line  s" " sample-line  s"     7 paint draw-it" sample-line
s" " sample-line  s" subjects" sample-line  s" " sample-line  s"   Nothing" sample-line
: sample-size ( -- n ) sample count entry-size ;
: in-sample? ( text length -- flag ) { text size } sample 1+ sample-size text size mentions-all? ;
T{ sample 1+ sample-size + 8 s" subjects" text= -> true }T
\ Names and all lines of the description count. Examples do not.
T{ s" paint" in-sample? s" COLOUR" in-sample? s" box" in-sample? s" draw-it" in-sample? -> true true true false }T
\ Several words can be in any order and on different lines, but all of them have to be there.
T{ s" box  colour" in-sample? s" box circle" in-sample? s" colour. It" in-sample? -> true false true }T
\ expect: paint             Choose a colour.
cr sample 1+ sample-size .summary
\ The search ends before the subjects.
T{ s" nothing" sample count .mentions -> false }T
T{ s" a.b c. d" first-sentence nip s" no end" first-sentence nip -> 6 6 }T
\ expect: 12345.
\ expect: 1234...
\ expect: 12...
cr s" 12345." 6 .shortened cr
cr s" 12345678" 7 .shortened cr
cr s" 12" 7 .shortened cr

\ expect: error: help-about needs a text to look for
help-about
\ expect: error: zebra is not mentioned in the word reference
help-about zebra
pages-free before !
s" help-about disk" look-up
\ expect some error
s" help-about zebra" look-up
T{ pages-free -> before @ }T
