\ HELP shows what the word reference says about a word, or which words there are about a subject.
\ HELP-ABOUT lists the words whose descriptions mention something.
\
\ tools/make-help.py makes forth/help.txt on the disk of the system from the pages in doc/words/. An entry begins
\ with a line that is not indented and starts with the name. Lines of a description are indented by two blanks, and
\ those of examples by at least four. The words come first, then the entry SUBJECTS, and then the subjects.

: line-size ( text length -- n ) 10 first-of ;
: entry-name ( entry length -- name length ) over >r line-size r> tuck swap bl first-of ;
: entry-size { text length | size -- n } \ of the first entry, up to the line where the next one begins
  begin
    text length size /string line-size 1+ +to size
    size length < 0= if length exit then
    text size + c@ bl >
  until size ;

\ These get a text from the user and all entries. The flag says whether there was one that fits.

\ A name can have two entries, as FILES is both a word and a subject. The one for the word is first.
: .entries { name size text length | entry found? -- found? }
  begin length 0> while
    text length entry-size to entry
    text entry entry-name name size text= if
      found? 0= if cr true to found? then  text entry type
    then
    text length entry /string to length to text
  repeat found? ;

: contains? { text length part size -- flag } \ capitals make no difference
  length size - 1+ 0 max 0 ?do text i + size part size text= if true exit then loop false ;
: example? ( line length -- flag ) 3 > if 2 + c@ bl = else drop false then ;
: mentions? { entry length part size | line -- flag } \ in the name or the description
  entry length entry-name part size contains? if true exit then
  begin
    entry length entry length line-size 1+ length min /string to length to entry
  length while
    entry length line-size to line
    entry line example? 0= if entry line part size contains? if true exit then then
  repeat false ;
\ Lines are broken anywhere, so this looks for each word of the text on its own.
: mentions-all? { entry length text size | part part-size -- flag }
  begin size while
    text size bl split to part-size to part to size to text
    entry length part part-size mentions? 0= if false exit then
  repeat true ;

\ The name, and as much of the first sentence as fits on the line
18 constant name-column
: first-sentence { line size -- line size }
  size 1 ?do line i + 1- c@ [char] . =  line i + c@ bl = and if line i exit then loop  line size ;
: .shortened { line size room -- } \ whole sentences end with a full stop
  size room > 0= if line size last-char [char] . = if line size type exit then then
  line  size room 3 - min  type ." ..." ;
: .summary { entry length | name-size line size -- }
  entry length entry-name type
  entry length entry-name nip to name-size
  entry length  2dup line-size 2 + over min  /string   \ the description begins after an empty line
  2dup line-size to size drop to line
  size if line size example? 0= if
    name-column name-size - 1 max spaces
    line size 2 /string first-sentence  transcript-width name-column name-size 1+ max -  .shortened
  then then cr ;
: .mentions { query query-size text length | entry found? -- found? }
  begin length 0> while
    text length entry-size to entry
    text entry entry-name s" subjects" text= if found? exit then
    text entry query query-size mentions-all? if
      found? 0= if cr true to found? then  text entry .summary
    then
    text length entry /string to length to text
  repeat found? ;

\ Runs one of the two words above with the text of the file.
: in-help { name size xt | text length -- found? }
  s" help.txt" read-part to length to text
  name size text length xt catch
  dup if nip nip nip nip then            \ after an error, there are four numbers below its code
  text length free-file throw ;

: help ( "name" -- ) \ without a name, all subjects
  parse-name dup 0= if 2drop s" subjects" then { name size }
  name size ['] .entries in-help 0= if name size s" is not in the word reference" error-about then ;
: help-about ( "text" -- ) \ the rest of the line
  10 parse -trailing { text size }
  size 0= abort" help-about needs a text to look for"
  text size ['] .mentions in-help 0= if text size s" is not mentioned in the word reference" error-about then ;

export help help-about
